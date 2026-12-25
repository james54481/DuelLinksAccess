using System;
using System.Linq;
using Il2CppYgomSystem.Htjson;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private bool IsRoomSearchFilter(GameObject root) => root != null && root.name == "HtjsonDialog"
            && DuelRoomSearchData.IsPage(GetTopVcRoot("content"))
            && root.GetComponentsInChildren<CheckBoxWidget>(false)
                .Any(box => box != null && DuelRoomSearchData.Path(box.gameObject, root, true) != null);

        private bool IsRoomSearchInfo(GameObject root) => root != null && root.name == "HtjsonDialog"
            && DuelRoomSearchData.IsPage(GetTopVcRoot("content"))
            && AccessibleUiText.ReadParts(root).Contains("決鬥室資訊");

        private void ApplyRoomSearchDialog(GameObject root)
        {
            if (IsRoomSearchInfo(root))
            {
                var parts = AccessibleUiText.ReadParts(root).Distinct().Where(text => text != "關閉"
                    && text != "決鬥室資訊").ToArray();
                _items.RemoveAll(item => item.Type == ItemType.Header || item.Type == ItemType.Information);
                int index = 0;
                foreach (string text in parts)
                    _items.Insert(index++, new DialogItem { Go = root, Label = text, Type = ItemType.Information });
                return;
            }
            if (!IsRoomSearchFilter(root)) return;
            foreach (var box in root.GetComponentsInChildren<CheckBoxWidget>(false))
            {
                string path = DuelRoomSearchData.Path(box.gameObject, root, true);
                if (path == null) continue;
                string title = DuelRoomSearchData.Text(path, "text");
                if (string.IsNullOrWhiteSpace(title)) continue;
                var go = box.gameObject;
                _items.RemoveAll(item => item.Go == go);
                _items.Add(new DialogItem { Go = root, SettingsTarget = go, Type = ItemType.Button,
                    Label = DuelRoomModePolicy.Label(title, null, box.isChecked, false),
                    LiveLabel = () => DuelRoomModePolicy.Label(title, null, box.isChecked, false),
                    NativeAction = () =>
                    {
                        if (GetTopVcRoot("dialog") != root || !LabelExtractor.IsAlive(go)
                            || !go.activeInHierarchy || !box.IsInteractable()
                            || DuelRoomSearchData.Path(go, root, true) != path) return;
                        var system = UnityEngine.EventSystems.EventSystem.current;
                        if (system == null) return;
                        box.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(system));
                        RoomModeChanged(root, go, title, () => DuelRoomModePolicy.Label(title, null, box.isChecked, false));
                    } });
            }
            var clear = root.GetComponentsInChildren<Button>(false).Where(button => button != null
                && button.gameObject.name == "btn" && button.transform.parent?.name == "div"
                && button.IsInteractable() && LabelExtractor.GetLabel(button.gameObject) == "Button").ToArray();
            if (clear.Length == 1)
            {
                var go = clear[0].gameObject;
                var item = _items.FirstOrDefault(i => i.Go == go);
                if (item == null) { item = new DialogItem { Go = go, Type = ItemType.Button }; _items.Add(item); }
                item.Label = Loc.Get("room_search_clear");
            }
            var order = root.GetComponentsInChildren<Transform>(true).Select((t, i) => new { t, i })
                .ToDictionary(p => p.t.GetInstanceID(), p => p.i);
            int Index(DialogItem item)
            {
                var target = item.SettingsTarget ?? item.Go;
                return target != null && order.TryGetValue(target.transform.GetInstanceID(), out int value) ? value : int.MaxValue;
            }
            _items.Sort((a, b) => Index(a).CompareTo(Index(b)));
        }
    }
}
