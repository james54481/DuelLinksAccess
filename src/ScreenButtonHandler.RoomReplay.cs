using System;
using System.Linq;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomGame.Menu;
using Il2CppYgomGame.Htjson;
using Il2CppYgomSystem.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private int _roomReplayCardRequest;
        private static string RoomReplayPath(GameObject go, GameObject root)
        {
            for (Transform t = go?.transform; t != null && t.gameObject != root; t = t.parent)
            foreach (string path in RoomMemberPaths(t.GetComponent<HtjsonNode>()))
            {
                string row = DuelRoomMainPolicy.ReplayRowPath(path);
                if (row != null) return row;
            }
            return null;
        }

        private static string ReplayText(string row, string key) =>
            LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(row + "." + key, "") ?? "")
                .Replace('\u00a0', ' ').Trim();

        private static bool InsideReplayElement(GameObject go, GameObject parent) =>
            go != null && parent != null && (go == parent || go.transform.IsChildOf(parent.transform));

        private void ApplyRoomReplays(GameObject root)
        {
            var controls = _items.Where(i => i.Go != null && (i.Go.name == "card" || i.Go.name == "btn"))
                .Select(item => new { Item = item, Path = RoomReplayPath(item.Go, root) })
                .Where(x => x.Path != null).GroupBy(x => x.Path).ToArray();
            foreach (var group in controls)
            {
                var parts = group.Select(x => x.Item).ToArray();
                var cards = parts.Where(x => x.Go.name == "card").ToArray();
                if (cards.Length == 0) continue;
                var row = parts[0].Go.transform;
                while (row != null && row.gameObject != root
                    && parts.Any(x => !InsideReplayElement(x.Go, row.gameObject))) row = row.parent;
                if (row == null || row.gameObject == root || row.GetComponent<ScrollRect>() != null) continue;
                var rowGo = row.gameObject;
                if (controls.Any(other => other.Key != group.Key
                    && other.Any(x => InsideReplayElement(x.Item.Go, rowGo)))) continue;

                string path = group.Key, title = ReplayText(path, "title"), time = ReplayText(path, "upload");
                if (title.Length == 0) continue;
                string Context() => time.Length > 0 ? Loc.Get("room_replay_time", title, time) : title;
                string context = Context();
                string key = "roomreplay:" + title + ":" + time;
                bool Fresh(GameObject go) => root == _screenRoot && LabelExtractor.IsAlive(go) && go.activeInHierarchy
                    && LabelExtractor.IsAlive(rowGo) && DuelRoomMainPolicy.ReplayRowsMatch(path,
                        RoomReplayPath(go, root) ?? RoomReplayPath(parts[0].Go, root),
                        title, ReplayText(path, "title"), time, ReplayText(path, "upload"));

                // Each card is its own native control. Position is used only to
                // distinguish the two previews in this already bound record.
                var ordered = cards.OrderBy(c => row.InverseTransformPoint(c.Go.transform.position).x).ToArray();
                bool twoSides = ordered.Length == 2
                    && row.InverseTransformPoint(ordered[0].Go.transform.position).x
                        < row.InverseTransformPoint(ordered[1].Go.transform.position).x;
                for (int i = 0; i < ordered.Length; i++)
                {
                    var card = ordered[i];
                    card.Label = twoSides
                        ? Loc.Get(i == 0 ? "room_replay_left" : "room_replay_right", context)
                        : Loc.Get("room_replay_preview", context);
                    card.RoomKey = key + ":card:" + i;
                    card.NativeAction = () => ReadRoomReplayCard(root, card.Go, () => Fresh(card.Go));
                }

                var buttons = parts.Where(x => x.Go.name == "btn").ToArray();
                string share = ReplayText(path, "share.label"), save = ReplayText(path, "save.label");
                foreach (var item in buttons)
                {
                    var widget = item.Go.GetComponentInParent<ButtonWidget>();
                    string text = widget != null ? RoomNavText(widget) : "";
                    string action = DuelRoomMainPolicy.ReplayAction(text, share, save, buttons.Length == 1);
                    if (action == null) continue;
                    item.Label = Loc.Get(action, context);
                    item.RoomKey = key + ":" + action;
                }

                // The record surface itself is not in the Selectable scan. Bind
                // the visible title/background, never a preview or share action.
                var rays = row.GetComponentsInChildren<Text>(false).Where(t => RoomText(t) == title).ToArray();
                if (rays.Length != 1 || ClientWork.getByJsonPath(path + ".link") == null) continue;
                var anchor = rays[0];
                var protectedTargets = parts.Select(p => p.Go).ToArray();
                if (protectedTargets.Any(p => InsideReplayElement(anchor.gameObject, p))) continue;
                _items.Add(new ScreenItem { Go = rowGo, Type = ItemType.Button, RoomKey = key, Label = Loc.Get("room_replay_play", context),
                    NativeAction = () =>
                    {
                        if (!Fresh(anchor.gameObject)) { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                        RevealArenaItem(rowGo);
                        Canvas.ForceUpdateCanvases();
                        if (!Fresh(anchor.gameObject)) { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                        if (ClickRoomReplayTitle(root, rowGo, anchor, protectedTargets))
                            _roomMainRestoreKey = key;
                        else ScreenReader.Say(Loc.Get("screen_click_error"));
                    } });
            }
        }

        private static int RoomReplayCardId(GameObject go)
        {
            if (go == null) return 0;
            var widget = go.GetComponentInParent<CardWidget>();
            if (widget == null) widget = go.GetComponentInChildren<CardWidget>(false);
            if (widget == null || !widget.gameObject.activeInHierarchy || !widget.loaded
                || widget.iid.GetCategory().ToString() != "CARD") return 0;
            return widget.iid.GetMrk();
        }

        private static int VisibleRoomReplayCard()
        {
            var detail = CardDetailViewControllerManager.Instance?.GetCardDetailVC();
            return detail?.gameObject?.activeInHierarchy == true ? detail.GetMrk() : 0;
        }

        private void ReadRoomReplayCard(GameObject root, GameObject go, Func<bool> fresh)
        {
            if (!fresh()) { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
            RevealArenaItem(go);
            Canvas.ForceUpdateCanvases();
            if (!fresh()) { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
            int previous = VisibleRoomReplayCard();
            int expected = RoomReplayCardId(go);
            int request = ++_roomReplayCardRequest;
            // Same native pointer sequence which opened the side card panel
            // in test291. Do not run anything on the replay row or Share.
            if (!ClickRoomSearch(root, go)) { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
            MelonLoader.MelonCoroutines.Start(AnnounceOpenedRoomReplayCard(go, fresh, request, previous, expected));
        }

        private System.Collections.IEnumerator AnnounceOpenedRoomReplayCard(GameObject go, Func<bool> fresh,
            int request, int previous, int expected)
        {
            float deadline = Time.unscaledTime + 1.8f;
            int last = 0;
            // A reused side panel may still show the previous card immediately
            // after input. Require the correct visible card to settle.
            yield return null;
            while (Time.unscaledTime < deadline)
            {
                if (request != _roomReplayCardRequest || !fresh() || _focusIndex < 0
                    || _focusIndex >= _items.Count || _items[_focusIndex].Go != go) yield break;
                if (expected <= 0) expected = RoomReplayCardId(go);
                int current = VisibleRoomReplayCard();
                if (DuelRoomMainPolicy.ReplayCardReady(previous, current, expected, last))
                {
                    string label = CardFormatter.FormatVerbose(current);
                    if (!string.IsNullOrWhiteSpace(label) && CardFormatter.GetName(current) != Loc.Get("duel_unknown_card"))
                    {
                        DebugLogger.Log(LogCategory.Handler, "RoomReplay", $"Read opened card: {current}");
                        ScreenReader.Say(label);
                        yield break;
                    }
                }
                last = current;
                yield return null;
            }
            ScreenReader.Say(Loc.Get("room_replay_card_unreadable"));
        }

        private static bool ClickRoomReplayTitle(GameObject root, GameObject row, Text anchor, GameObject[] subControls)
        {
            var system = EventSystem.current;
            var rect = anchor?.rectTransform;
            if (system == null || rect == null) return false;
            var canvas = anchor.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var area = rect.rect;
            // Use the title strip, including its blank stretch, not the share row.
            foreach (float fraction in new[] { .5f, .7f, .25f })
            {
                var local = new Vector3(area.xMin + area.width * fraction, area.center.y, 0f);
                var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(local));
                if (point.x < 0 || point.y < 0 || point.x >= Screen.width || point.y >= Screen.height) continue;
                var pointer = new PointerEventData(system) { position = point, pressPosition = point,
                    button = PointerEventData.InputButton.Left, pointerId = -1, eligibleForClick = true };
                var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
                system.RaycastAll(pointer, hits);
                if (hits.Count == 0) continue;
                var hit = hits[0];
                var target = hit.gameObject;
                if (!InsideReplayElement(target, row) || subControls.Any(p => InsideReplayElement(target, p))) continue;
                var owner = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                if (!InsideReplayElement(owner, row) || !InsideReplayElement(owner, root)
                    || subControls.Any(p => InsideReplayElement(owner, p))) continue;
                var selectable = owner.GetComponent<Selectable>();
                if (selectable != null && !selectable.IsInteractable()) continue;
                pointer.pointerCurrentRaycast = hit;
                pointer.pointerPressRaycast = hit;
                pointer.pointerPress = owner;
                ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
                return ExecuteEvents.Execute(owner, pointer, ExecuteEvents.pointerClickHandler);
            }
            return false;
        }
    }
}
