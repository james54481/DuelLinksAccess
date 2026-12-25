using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;
using SelectWidget = Il2CppYgomGame.Htjson.SelectWidget;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private float _roomSearchPollAt;
        private GameObject _roomSearchRoot;
        private string _roomSearchSignature, _roomSearchFocusKey;

        private string RoomSearchSignature(GameObject root) => string.Join("|",
            root.GetComponentsInChildren<Selectable>(false).Select(control =>
                control.GetInstanceID() + ":" + control.IsInteractable()))
            + "|" + string.Join("|", root.GetComponentsInChildren<SelectWidget>(false)
                .Select(select => select.label?.text ?? ""));

        private void PollRoomSearch()
        {
            if (_screenRoot == null || _screenRoot != _roomSearchRoot || Time.unscaledTime < _roomSearchPollAt) return;
            _roomSearchPollAt = Time.unscaledTime + 0.4f;
            string signature = RoomSearchSignature(_screenRoot);
            if (signature == _roomSearchSignature) return;
            _roomSearchFocusKey = _focusIndex >= 0 && _focusIndex < _items.Count ? _items[_focusIndex].RoomKey : null;
            _roomSearchSignature = signature;
            _tabRescanDelay = 0.1f;
        }

        private bool RestoreRoomSearchFocus()
        {
            if (_roomSearchFocusKey == null || _roomSearchRoot != _screenRoot) return false;
            string key = _roomSearchFocusKey;
            _roomSearchFocusKey = null;
            int index = _items.FindIndex(item => item.RoomKey == key);
            if (index < 0) return false;
            _focusIndex = index;
            AnnounceCurrentItem();
            return true;
        }

        private bool ClickRoomSearch(GameObject root, GameObject go)
        {
            if (root != _screenRoot || !LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return false;
            var selectable = go.GetComponent<Selectable>();
            if (selectable == null || !selectable.IsInteractable()) return false;
            var system = EventSystem.current;
            if (system == null) return false;
            var ev = new PointerEventData(system);
            ExecuteEvents.Execute(go, ev, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, ev, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, ev, ExecuteEvents.pointerClickHandler);
            return true;
        }

        private void ApplyRoomSearch(GameObject root)
        {
            if (!DuelRoomSearchData.IsPage(root)) return;
            _roomSearchRoot = root;
            var inputs = root.GetComponentsInChildren<InputField>(false)
                .Where(field => field != null && field.gameObject.activeInHierarchy).ToArray();
            bool IsSpectatorId(InputField field)
            {
                var placeholder = field.placeholder?.TryCast<Text>();
                return DuelRoomSearchPolicy.IsSpectatorId(placeholder != null ? placeholder.text : null)
                    || DuelRoomSearchPolicy.IsSpectatorId(LabelExtractor.GetLabel(field.gameObject));
            }
            bool spectatorPage = inputs.Length == 1 && IsSpectatorId(inputs[0]);
            foreach (var item in _items.ToArray())
            {
                if (item.Go == null || !item.Go.transform.IsChildOf(root.transform)) continue;
                var go = item.Go;
                string row = DuelRoomSearchData.Path(go, root, false);
                if (row != null)
                {
                    string expected = DuelRoomSearchData.Target(row, true);
                    item.RoomKey = "info:" + row;
                    item.LiveLabel = () => Loc.Get("room_search_info", DuelRoomSearchData.Summary(row) ?? Loc.Get("room_unknown"));
                    item.Label = item.LiveLabel();
                    item.NativeAction = () =>
                    {
                        if (DuelRoomSearchData.Path(go, root, false) != row
                            || !DuelRoomSearchPolicy.SameTarget(expected, DuelRoomSearchData.Target(row, true)))
                        { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                        if (!ClickRoomSearch(root, go)) ScreenReader.Say(Loc.Get("screen_click_error"));
                    };
                    continue;
                }
                var input = go.GetComponent<InputField>();
                if (input != null)
                {
                    bool spectatorId = spectatorPage && input == inputs[0];
                    string focusKey = spectatorId ? "spectator-id" : "id";
                    item.RoomKey = focusKey;
                    item.LiveLabel = () => Loc.Get(DuelRoomSearchPolicy.IdLabelKey(spectatorId), string.IsNullOrWhiteSpace(input.text)
                        ? Loc.Get("room_input_empty") : input.text);
                    item.Label = item.LiveLabel();
                    item.NativeAction = () => AccessibleTextEditor.Open(input,
                        spectatorId ? TextEditPurpose.RoomSpectatorId : TextEditPurpose.RoomId,
                        () => root == _screenRoot && input != null && input.gameObject.activeInHierarchy
                            && (!spectatorId || IsSpectatorId(input)),
                        () => { _roomSearchFocusKey = focusKey; _tabRescanDelay = 0.15f; });
                }
                else if (go.name == "btn" && item.Label == "按全新篩選")
                {
                    item.RoomKey = "expand";
                    item.LiveLabel = () => Loc.Get(root.GetComponentsInChildren<SelectWidget>(false).Length > 0
                        ? "room_filters_expanded" : "room_filters_collapsed");
                    item.Label = item.LiveLabel();
                    item.NativeAction = () => { _roomSearchFocusKey = "expand"; ClickRoomSearch(root, go); _tabRescanDelay = 0.2f; };
                }
                else if (item.Label == "文字搜尋") { item.RoomKey = "text"; }
                else if (item.Label == "篩選") { item.RoomKey = "filter"; }
                else if (item.Label == "搜尋")
                {
                    item.RoomKey = spectatorPage ? "spectator-search" : "search";
                    item.Label = Loc.Get(DuelRoomSearchPolicy.IdSearchKey(spectatorPage));
                }
                else if (go.name == "SelectImage")
                {
                    var select = go.GetComponentInParent<SelectWidget>();
                    if (select != null && select.transform.IsChildOf(root.transform))
                    {
                        item.RoomKey = "sort";
                        item.LiveLabel = () => Loc.Get("room_search_sort", LabelExtractor.StripRichText(select.label?.text ?? ""));
                        item.Label = item.LiveLabel();
                    }
                }
            }

            // Mouse verification: the scanned btn opens the i-information
            // window. The room card itself owns the separate entry action.
            var roomInfos = _items.Where(item => item.RoomKey?.StartsWith("info:", StringComparison.Ordinal) == true)
                .GroupBy(item => item.RoomKey).ToArray();
            foreach (var group in roomInfos)
            {
                if (group.Count() != 1) continue;
                var info = group.Single();
                string row = info.RoomKey.Substring("info:".Length);
                var card = RoomCard(root, info.Go, row);
                string expected = DuelRoomSearchData.Target(row, false);
                if (card == null || string.IsNullOrWhiteSpace(expected))
                {
                    DebugLogger.Log(LogCategory.Handler, "RoomEntry", $"No unique native card for {row}");
                    continue;
                }
                var join = new ScreenItem { Go = card.gameObject, Type = ItemType.Button,
                    RoomKey = "join:" + row,
                    LiveLabel = () => Loc.Get(DuelRoomSearchPolicy.EntryKey(spectatorPage),
                        DuelRoomSearchData.Summary(row) ?? Loc.Get("room_unknown")),
                    NativeAction = () => OpenRoomEntry(root, info.Go, row, expected) };
                join.Label = join.LiveLabel();
                _items.Insert(_items.IndexOf(info), join);
            }
            _roomSearchSignature = RoomSearchSignature(root);
            DebugLogger.Log(LogCategory.Handler, "RoomSearch", $"join={_items.Count(i => i.RoomKey?.StartsWith("join:") == true)} info={_items.Count(i => i.RoomKey?.StartsWith("info:") == true)}");
        }
    }
}
