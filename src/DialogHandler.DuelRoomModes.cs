using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppYgomSystem.Htjson;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private GameObject _roomModeRefreshRoot, _roomModeRefreshTarget;
        private string _roomModeRefreshTitle;
        private Func<string> _roomModeRefreshLabel;

        private sealed class RoomModeRow
        {
            internal CheckBoxWidget Choice;
            internal GameObject Row;
            internal string Title, Description;
        }

        private static bool IsRoomCreateOwner(GameObject root)
        {
            if (root == null || root.name != "HtjsonPage") return false;
            foreach (var node in root.GetComponentsInChildren<HtjsonNode>(false))
                foreach (string key in new[] { "%datapath%", "%sublooppath%", "%basepath%" })
                    if (node?.replaceParam != null && node.replaceParam.TryGetValue(key, out var value)
                        && DuelRoomLabelPolicy.Page(value?.ToString()) == "CreatePage") return true;
            return false;
        }

        private static RoomModeRow ReadRoomModeRow(CheckBoxWidget choice, GameObject root)
        {
            if (choice == null || choice.name != "radio" || !choice.isRadio
                || !choice.gameObject.activeInHierarchy) return null;
            RoomModeRow result = null;
            for (var t = choice.transform; t != null && t != root.transform; t = t.parent)
            {
                // A radio and its text must belong to one native row, never to
                // the whole dialog or to a neighbouring rule.
                var choices = t.GetComponentsInChildren<CheckBoxWidget>(false);
                if (choices.Length > 1) break;
                var parts = AccessibleUiText.ReadParts(t.gameObject).Distinct().ToArray();
                string title = DuelRoomModePolicy.Title(parts);
                if (title == null) continue;
                string description = parts.FirstOrDefault(p => p != title && p != "radio"
                    && p != "開" && p != "關" && p != "EX技能公佈" && p != "公開牌組"
                    && p != "開始" && p != "結束" && p != "･･･");
                result = new RoomModeRow { Choice = choice, Row = t.gameObject,
                    Title = title, Description = description };
            }
            return result;
        }

        private List<RoomModeRow> ReadRoomModeRows(GameObject root)
        {
            if (root == null || root.name != "HtjsonDialog" || GetTopVcRoot("dialog") != root
                || !IsRoomCreateOwner(GetTopVcRoot("content"))) return null;
            try
            {
                var choices = root.GetComponentsInChildren<CheckBoxWidget>(false)
                    .Where(c => c != null && c.name == "radio" && c.isRadio).ToArray();
                var rows = choices.Select(c => ReadRoomModeRow(c, root)).ToList();
                if (rows.Any(row => row == null) || DuelRoomModePolicy.Kind(rows.Select(row => row.Title).ToArray(), true) == null)
                    return null;
                return rows;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "DuelRoomMode", $"Read: {ex.GetType().Name}");
                return null;
            }
        }

        private void RoomModeChanged(GameObject root, GameObject target, string title, Func<string> label)
        {
            _roomModeRefreshRoot = root;
            _roomModeRefreshTarget = target;
            _roomModeRefreshTitle = title;
            _roomModeRefreshLabel = label;
            _tabRescanDelay = 0.2f;
        }

        private bool RestoreRoomModeFocus(GameObject root)
        {
            if (_roomModeRefreshRoot == null) return false;
            var target = _roomModeRefreshTarget;
            var owner = _roomModeRefreshRoot;
            var label = _roomModeRefreshLabel;
            var title = _roomModeRefreshTitle;
            _roomModeRefreshRoot = _roomModeRefreshTarget = null;
            _roomModeRefreshTitle = null;
            _roomModeRefreshLabel = null;
            if (root != owner) return false;
            int index = _items.FindIndex(item => item.SettingsTarget == target || item.Go == target);
            if (index < 0 && title != null)
                index = _items.FindIndex(item => item.Label.StartsWith(Loc.Get("deck_auto_selected", title), StringComparison.Ordinal)
                    || item.Label.StartsWith(Loc.Get("deck_auto_not_selected", title), StringComparison.Ordinal));
            if (index < 0) return false;
            _focusIndex = index;
            _textMode = false;
            var native = (_items[index].SettingsTarget ?? _items[index].Go)?.GetComponent<CheckBoxWidget>();
            ScreenReader.Say(native != null ? DuelRoomModePolicy.Label(title, null, native.isChecked, false)
                : (LabelExtractor.IsAlive(target) ? label?.Invoke() : null) ?? _items[index].Label);
            return true;
        }

        private void ClearRoomModeRefresh()
        {
            _roomModeRefreshRoot = _roomModeRefreshTarget = null;
            _roomModeRefreshTitle = null;
            _roomModeRefreshLabel = null;
        }

        private void ApplyRoomModeRows(GameObject root, List<RoomModeRow> rows)
        {
            if (rows == null || GetTopVcRoot("dialog") != root) return;
            foreach (var row in rows)
            {
                var native = row.Choice;
                // Remove generic radio/header duplicates only within this row.
                _items.RemoveAll(item => item.Go != null && (item.Go == native.gameObject
                    || (item.Type == ItemType.Header && item.Label == row.Title
                        && item.Go.transform.IsChildOf(row.Row.transform))));
                // DialogHandler validates NativeAction ownership against Go.
                // Keep Go as the dialog root and the actual radio as its target.
                _items.Add(new DialogItem { Go = root, SettingsTarget = native.gameObject, Type = ItemType.Button,
                    Label = DuelRoomModePolicy.Label(row.Title, row.Description, native.isChecked, true),
                    LiveLabel = () => DuelRoomModePolicy.Label(row.Title, row.Description, native.isChecked, true),
                    NativeAction = () =>
                    {
                        if (GetTopVcRoot("dialog") != root || !LabelExtractor.IsAlive(native.gameObject)
                            || !native.gameObject.activeInHierarchy || !native.IsInteractable()) return;
                        var system = UnityEngine.EventSystems.EventSystem.current;
                        if (system == null) return;
                        native.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(system));
                        RoomModeChanged(root, native.gameObject, row.Title,
                            () => DuelRoomModePolicy.Label(row.Title, null, native.isChecked, false));
                    } });
            }

            // The observed EX-skill/public-deck switch may be disabled for the
            // current radio choice. Include its real state as information then.
            foreach (var toggle in root.GetComponentsInChildren<Toggle>(false))
            {
                string title = null;
                for (var t = toggle.transform; t != null && t != root.transform; t = t.parent)
                {
                    if (t.GetComponentsInChildren<Toggle>(false).Length != 1) break;
                    var parts = AccessibleUiText.ReadParts(t.gameObject);
                    var names = parts.Where(p => p == "EX技能公佈" || p == "公開牌組").Distinct().ToArray();
                    if (names.Length == 1) { title = names[0]; break; }
                }
                if (title == null) continue;
                string name = title;
                Func<string> label = () => Loc.Get(toggle.isOn ? "room_switch_on" : "room_switch_off", name)
                    + (toggle.IsInteractable() ? "" : Loc.Get("room_control_disabled"));
                _items.RemoveAll(item => item.Go == toggle.gameObject);
                _items.Add(new DialogItem { Go = root, SettingsTarget = toggle.gameObject, Label = label(), LiveLabel = label,
                    Type = toggle.IsInteractable() ? ItemType.Button : ItemType.Information,
                    NativeAction = () =>
                    {
                        if (GetTopVcRoot("dialog") != root || !LabelExtractor.IsAlive(toggle.gameObject)
                            || !toggle.gameObject.activeInHierarchy || !toggle.IsInteractable()) return;
                        var system = UnityEngine.EventSystems.EventSystem.current;
                        if (system == null) return;
                        var ev = new UnityEngine.EventSystems.PointerEventData(system);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(toggle.gameObject, ev,
                            UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                        RoomModeChanged(root, toggle.gameObject, name, label);
                    } });
            }
            // Keep the native reading order even after combining row headers.
            var order = root.GetComponentsInChildren<Transform>(true).Select((t, i) => new { t, i })
                .ToDictionary(p => p.t.GetInstanceID(), p => p.i);
            int Index(DialogItem item)
            {
                var target = item.SettingsTarget ?? item.Go;
                return target != null && order.TryGetValue(target.transform.GetInstanceID(), out int index) ? index : int.MaxValue;
            }
            _items.Sort((a, b) => Index(a).CompareTo(Index(b)));
            DebugLogger.Log(LogCategory.Handler, "DuelRoomMode", $"Combined {rows.Count} native choices");
        }
    }
}
