using System;
using System.Linq;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static readonly string[] RoomBindingKeys = { "%datapath%", "%sublooppath%", "%basepath%" };

        private static string RoomPage(GameObject root)
        {
            if (root == null || root.name != "HtjsonPage") return null;
            foreach (var node in root.GetComponentsInChildren<HtjsonNode>(false))
                foreach (string key in RoomBindingKeys)
                    if (node?.replaceParam != null && node.replaceParam.TryGetValue(key, out var raw))
                    {
                        string page = DuelRoomLabelPolicy.Page(raw?.ToString());
                        if (page != null) return page;
                    }
            return null;
        }

        private static Transform RoomField(GameObject go, GameObject root, out string path)
        {
            path = null;
            Transform row = null;
            for (var current = go.transform; current != null && current != root.transform; current = current.parent)
            {
                var data = current.GetComponent<HtjsonNode>()?.replaceParam;
                if (data == null) continue;
                foreach (string key in RoomBindingKeys)
                    if (data.TryGetValue(key, out var value))
                    {
                        string candidate = DuelRoomLabelPolicy.Field(value?.ToString());
                        if (candidate == null) continue;
                        if (path != null && candidate != path) return row;
                        path = candidate;
                        row = current;
                    }
            }
            return row;
        }

        private static string RoomSwitchTitle(GameObject go, GameObject root)
        {
            // Some Htjson toggle rows have no per-field binding on the actuator.
            // Accept only a small subtree containing this switch and one unique
            // rendered label; never borrow a neighbouring setting's label.
            for (var current = go.transform; current != null && current != root.transform; current = current.parent)
            {
                var controls = current.GetComponentsInChildren<Selectable>(false);
                if (controls.Length > 1) break;
                string title = DuelRoomLabelPolicy.UniqueSwitchTitle(AccessibleUiText.ReadParts(current.gameObject));
                if (title != null) return title;
            }
            return null;
        }

        private static string ReadRoomField(GameObject go, GameObject root, string fallback)
        {
            if (!LabelExtractor.IsAlive(go) || !go.activeInHierarchy || root == null
                || !go.transform.IsChildOf(root.transform)) return fallback;
            try
            {
                var row = RoomField(go, root, out string path);
                string title = path == null ? null : LabelExtractor.StripRichText(
                    ClientWork.getStringByJsonPath(path + ".label", "")).Trim();
                var toggle = go.GetComponent<Toggle>();
                var checkbox = go.GetComponent<CheckBoxWidget>();
                if (toggle != null || checkbox != null)
                {
                    if (string.IsNullOrWhiteSpace(title)) title = RoomSwitchTitle(go, root);
                    return DuelRoomLabelPolicy.Render(title, null, false,
                        toggle != null ? toggle.isOn : checkbox.isChecked) ?? fallback;
                }
                if (string.IsNullOrWhiteSpace(title)) return fallback;
                var select = go.GetComponentInParent<Il2CppYgomGame.Htjson.SelectWidget>();
                string value = select != null && select.transform.IsChildOf(root.transform)
                    ? LabelExtractor.StripRichText(select.label?.text ?? "").Trim() : null;
                if (string.IsNullOrWhiteSpace(value) && row != null
                    && row.GetComponentsInChildren<Selectable>(false).Length <= 2)
                {
                    // Rule/type change buttons render their current value beside
                    // the button. Stay within the exact native field binding.
                    var values = AccessibleUiText.ReadParts(row.gameObject).Distinct()
                        .Where(x => x != title && x != "變更" && x != "Change").ToArray();
                    if (values.Length == 1) value = values[0];
                }
                return DuelRoomLabelPolicy.Render(title, value,
                    fallback == "變更" || fallback == "Change", null) ?? fallback;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "DuelRoom", $"Field label: {ex.GetType().Name}");
                return fallback;
            }
        }

        private void ApplyDuelRoomLabels(GameObject root)
        {
            string page = RoomPage(root);
            if (page == null) return;
            _items.RemoveAll(item => item.Go != null && item.Go.GetComponentInParent<Scrollbar>() != null);
            foreach (var item in _items)
            {
                if (item.Go == null) continue;
                var go = item.Go;
                if (go.name == "BackButton") { item.Label = Loc.Get("screen_back"); continue; }
                if (go.name == "HomeButton") { item.Label = Loc.Get("deck_view_home"); continue; }
                if (!go.transform.IsChildOf(root.transform)) continue;
                string fallback = item.Label;
                if (go.name == "WrapInputField(Clone)")
                    item.LiveLabel = () => Loc.Get(page == "CreatePage" ? "room_name_field" : "room_id_field",
                        LabelExtractor.GetLabel(go));
                else item.LiveLabel = () => ReadRoomField(go, root, fallback);
                item.Label = item.LiveLabel();
                DebugLogger.Log(LogCategory.Handler, "DuelRoom", $"Control={go.name} field={RoomFieldPath(go, root)} labeled={item.Label != fallback}");

                if (page == "CreatePage" && (go.GetComponent<Toggle>() != null || go.GetComponent<CheckBoxWidget>() != null))
                    item.NativeAction = () =>
                    {
                        if (_screenRoot != root || !LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return;
                        var control = go.GetComponent<Selectable>();
                        if (control == null || !control.IsInteractable()) return;
                        var system = UnityEngine.EventSystems.EventSystem.current;
                        if (system == null) return;
                        var ev = new UnityEngine.EventSystems.PointerEventData(system);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(go, ev, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(go, ev, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(go, ev, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                        ScreenReader.Say(item.LiveLabel());
                    };
            }
        }

        private static string RoomFieldPath(GameObject go, GameObject root)
        {
            RoomField(go, root, out string path);
            return path ?? "unbound";
        }
    }
}
