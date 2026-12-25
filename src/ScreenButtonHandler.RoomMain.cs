using System;
using System.Linq;
using Il2CppYgomGame.Htjson;
using Il2CppYgomSystem.Htjson;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private GameObject _roomMainRoot;
        private string _roomMainSignature, _roomMainRestoreKey;
        private float _roomMainPollAt;

        private static bool IsRoomMain(GameObject root)
        {
            if (root == null || root.name != "HtjsonPage") return false;
            foreach (var node in root.GetComponentsInChildren<HtjsonNode>(false))
                if (node?.replaceParam != null)
                    foreach (string key in new[] { "%basepath%", "%datapath%", "%sublooppath%" })
                        if (node.replaceParam.TryGetValue(key, out var value) && DuelRoomMainPolicy.Page(value?.ToString())) return true;
            return false;
        }

        private static string RoomText(Text text) => text != null && text.gameObject.activeInHierarchy
            ? LabelExtractor.StripRichText(text.text ?? "").Trim() : "";
        private static string RoomNavText(ButtonWidget widget)
        {
            string text = RoomText(widget.labelText);
            return text.Length > 0 ? text : LabelExtractor.StripRichText(widget.label ?? "").Trim();
        }
        private static string RoomAction(Il2CppSystem.Object link) => link?.ToString() ?? "";
        private static string RoomTableIdentity(RoomTableWidget table) => RoomText(table.tableTagText)
            + "|" + RoomText(table.playerInfoL?.playerName) + "|" + RoomText(table.playerInfoR?.playerName);
        private static string RoomMainSignature(GameObject root) => string.Join(";",
            root.GetComponentsInChildren<RoomTableWidget>(false).Select(table => table.GetInstanceID() + ":"
                + RoomTableIdentity(table) + ":" + RoomText(table.centerBtnText)
                + ":" + RoomText(table.playerInfoL?.commentText) + ":" + RoomText(table.playerInfoR?.commentText)))
            + "|" + string.Join(";", root.GetComponentsInChildren<ButtonWidget>(false)
                .Where(w => w != null && w.button != null).Select(w => w.GetInstanceID() + ":" + w.button.interactable));

        private void PollRoomMain()
        {
            if (_screenRoot == null || _screenRoot != _roomMainRoot || Time.unscaledTime < _roomMainPollAt) return;
            _roomMainPollAt = Time.unscaledTime + 0.5f;
            string signature = RoomMainSignature(_screenRoot);
            if (signature == _roomMainSignature) return;
            _roomMainRestoreKey ??= _focusIndex >= 0 && _focusIndex < _items.Count ? _items[_focusIndex].RoomKey : null;
            _roomMainSignature = signature;
            _tabRescanDelay = 0.15f;
        }

        private bool RestoreRoomMainFocus()
        {
            if (_roomMainRestoreKey == null || !IsRoomMain(_screenRoot)) return false;
            string key = _roomMainRestoreKey;
            _roomMainRestoreKey = null;
            int index = _items.FindIndex(item => item.RoomKey == key);
            if (index < 0) return false;
            _focusIndex = index;
            AnnounceCurrentItem();
            return true;
        }

        private void AddRoomTableAction(GameObject root, RoomTableWidget table, GameObject go, string key,
            Func<string> label, Func<Il2CppSystem.Object> link, Action action)
        {
            if (go == null || !go.activeInHierarchy || go.GetComponent<Selectable>() is not Selectable control
                || !control.IsInteractable() || string.IsNullOrWhiteSpace(RoomAction(link()))) return;
            string identity = RoomTableIdentity(table), expected = RoomAction(link());
            _items.Add(new ScreenItem { Go = go, Type = ItemType.Button, RoomKey = key,
                Label = label(), LiveLabel = label,
                NativeAction = () =>
                {
                    if (_screenRoot != root || !LabelExtractor.IsAlive(table.gameObject)
                        || !LabelExtractor.IsAlive(go) || !go.activeInHierarchy || !control.IsInteractable()) return;
                    if (RoomTableIdentity(table) != identity || !DuelRoomMainPolicy.SameAction(expected, RoomAction(link())))
                    { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                    action();
                } });
        }

        private void AddRoomPlayer(GameObject root, RoomTableWidget table, bool left, string tableKey)
        {
            var player = left ? table.playerInfoL : table.playerInfoR;
            if (player == null || string.IsNullOrWhiteSpace(RoomText(player.playerName))) return;
            string side = left ? "L" : "R";
            string Name() => RoomText(player.playerName);
            string Table() => RoomText(table.tableTagText);
            GameObject Control(Image image) => image == null || !image.gameObject.activeInHierarchy
                ? null : image.GetComponentInParent<Selectable>()?.gameObject;
            AddRoomTableAction(root, table, Control(player.emblemImage), tableKey + ":player:" + side,
                () => Loc.Get("room_player_icon", Table(), Name()),
                () => left ? table.lemblemLink : table.remblemLink,
                () => { if (left) table.OnIconBtnL(); else table.OnIconBtnR(); });
            string comment = RoomText(player.commentText);
            bool empty = DuelRoomMainPolicy.EmptyComment(comment, RoomTableWidget.COMMENT_EMPTY);
            var commentGo = Control(player.commentBase);
            var commentLink = left ? table.lcommentLink : table.rcommentLink;
            if (!empty && string.IsNullOrWhiteSpace(RoomAction(commentLink)))
                _items.Add(new ScreenItem { Go = player.commentText.gameObject, Type = ItemType.Information,
                    RoomKey = tableKey + ":comment:" + side,
                    Label = Loc.Get("room_player_comment", Table(), Name(), comment),
                    LiveLabel = () => Loc.Get("room_player_comment", Table(), Name(), RoomText(player.commentText)) });
            else
                AddRoomTableAction(root, table, commentGo, tableKey + ":comment:" + side,
                    () => empty ? Loc.Get("room_player_comment_options", Table(), Name())
                        : Loc.Get("room_player_comment", Table(), Name(), RoomText(player.commentText)),
                    () => left ? table.lcommentLink : table.rcommentLink,
                    () => { if (left) table.OnCommentBtnL(); else table.OnCommentBtnR(); });
            AddRoomTableAction(root, table, Control(player.exSkillImage), tableKey + ":skill:" + side,
                () => Loc.Get("room_player_exskill", Table(), Name()),
                () => left ? table.lExSkillLink : table.rExSkillLink,
                () => { if (left) table.OnExSkillBtnL(); else table.OnExSkillBtnR(); });
        }

        private void ApplyRoomMain(GameObject root)
        {
            if (!IsRoomMain(root)) return;
            _roomMainRoot = root;
            var tables = root.GetComponentsInChildren<RoomTableWidget>(false)
                .Where(t => t != null && t.gameObject.activeInHierarchy).ToArray();
            foreach (var table in tables)
            {
                var controls = _items.Where(item => item.Go != null && item.Go.transform.IsChildOf(table.transform)).ToArray();
                var backgrounds = controls.Where(item => item.Go.name == "Info").ToArray();
                var bg = backgrounds.Length == 1 ? backgrounds[0].Go : null;
                _items.RemoveAll(item => item.Go != null && item.Go.transform.IsChildOf(table.transform));
                string key = "table:" + table.GetInstanceID();
                Func<string> summary = () => DuelRoomMainPolicy.Summary(RoomText(table.tableTagText),
                    RoomText(table.playerInfoL?.playerName), RoomText(table.playerInfoR?.playerName));
                _items.Add(new ScreenItem { Go = table.gameObject, Label = summary(), LiveLabel = summary,
                    RoomKey = key + ":summary", Type = ItemType.Information });
                AddRoomTableAction(root, table, bg, key + ":entry", () => Loc.Get("room_table_entry", summary()),
                    () => table.bgLink, table.OnBgBtn);
                // Keep a distinct center target only when the native action
                // differs from the background target. Its exact purpose is not
                // inferred from the decorative versus glyph.
                if (RoomAction(table.centerLink) != RoomAction(table.bgLink))
                    AddRoomTableAction(root, table, table.centerBtn?.gameObject, key + ":center",
                        () => Loc.Get("room_table_center", RoomText(table.tableTagText), RoomText(table.centerBtnText)),
                        () => table.centerLink, table.OnCenterBtn);
                AddRoomPlayer(root, table, true, key);
                AddRoomPlayer(root, table, false, key);
            }
            ApplyRoomMembers(root);
            ApplyRoomReplays(root);
            _items.RemoveAll(item => item.Go != null && item.Go.GetComponentInParent<Scrollbar>() != null);
            foreach (var item in _items)
            {
                if (item.Go == null) continue;
                if (item.Go.name == "HomeButton") item.Label = Loc.Get("deck_view_home");
                if (item.Go.name == "BackButton") item.Label = Loc.Get("screen_back");
            }
            var unnamed = _items.Where(item => item.Go != null && item.Go.name == "btn" && item.Label == "Button"
                && item.Go.GetComponentInParent<RoomTableWidget>() == null).ToArray();
            if (unnamed.Length == 1) unnamed[0].Label = Loc.Get("room_main_information");
            // Only the observed three sibling navigation widgets form a tab
            // group. A replay row with a similar caption is not a tab.
            var navGroups = root.GetComponentsInChildren<ButtonWidget>(false).Where(w => w != null && w.button != null
                && w.transform.parent != null && w.GetComponentInParent<RoomTableWidget>() == null
                && DuelRoomMainPolicy.Tab(RoomNavText(w)))
                .GroupBy(w => w.transform.parent.GetInstanceID())
                .Where(group => group.Count() == 3 && group.Select(RoomNavText).Distinct().Count() == 3).ToArray();
            var nav = navGroups.Length == 1 ? navGroups[0].ToArray() : new ButtonWidget[0];
            int disabled = nav.Count(w => !w.button.IsInteractable());
            foreach (var widget in nav)
            {
                string title = RoomNavText(widget);
                var go = widget.button.gameObject;
                _items.RemoveAll(item => item.Go == go);
                Func<string> label = () => DuelRoomMainPolicy.SelectedTab(widget.button.IsInteractable(), nav.Length, disabled) == true
                    ? Loc.Get("deck_auto_selected", title) : title;
                _items.Add(new ScreenItem { Go = go, Type = ItemType.Button, RoomKey = "roomtab:" + title,
                    Label = label(), LiveLabel = label,
                    NativeAction = () =>
                    {
                        if (_screenRoot != root || !LabelExtractor.IsAlive(go)) return;
                        if (!widget.button.IsInteractable()) { ScreenReader.Say(label()); return; }
                        _roomMainRestoreKey = "roomtab:" + title;
                        ClickRoomSearch(root, go);
                        _tabRescanDelay = 0.3f;
                    } });
            }
            if (tables.Length > 0)
            {
                var order = root.GetComponentsInChildren<Transform>(true).Select((t, index) => new { t, index })
                    .ToDictionary(x => x.t.GetInstanceID(), x => x.index);
                int firstTable = order[tables[0].transform.GetInstanceID()];
                var header = root.GetComponentsInChildren<Text>(false).Where(text => text != null
                    && text.gameObject.activeInHierarchy && order[text.transform.GetInstanceID()] < firstTable)
                    .Select(RoomText).Where(text => text.Length > 0 && text != "退出" && !DuelRoomMainPolicy.Tab(text)).Distinct();
                string summary = string.Join("，", header);
                if (summary.Length > 0) _items.Insert(0, new ScreenItem { Go = root, Type = ItemType.Information,
                    RoomKey = "roomheader", Label = summary, LiveLabel = () => string.Join("，", header) });
            }
            var dom = root.GetComponentsInChildren<Transform>(true).Select((t, index) => new { t, index })
                .ToDictionary(x => x.t.GetInstanceID(), x => x.index);
            var sorted = _items.Select((item, index) => new { item, index })
                .OrderBy(x => x.item.Go != null && dom.TryGetValue(x.item.Go.transform.GetInstanceID(), out int position) ? position : int.MaxValue)
                .ThenBy(x => x.index).Select(x => x.item).ToArray();
            _items.Clear(); _items.AddRange(sorted);
            _roomMainSignature = RoomMainSignature(root);
            DebugLogger.Log(LogCategory.Handler, "RoomMain", $"Native tables={tables.Length} navigation={nav.Length} items={_items.Count}");
        }
    }
}
