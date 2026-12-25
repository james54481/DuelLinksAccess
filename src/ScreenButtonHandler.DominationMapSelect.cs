using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static ScrollRect DominationMapScroll(GameObject go)
        {
            var scroll = go?.GetComponentInParent<ScrollRect>();
            return scroll != null && scroll.name == "body" && scroll.content != null
                && scroll.content.name == "ScrollContent" && go.transform.IsChildOf(scroll.content)
                && DominationOwnParam(scroll.gameObject, "%basepath%") == DominationMapPolicy.MapListPath
                ? scroll : null;
        }

        private static int DominationMapListIndex(GameObject go)
            => DominationMapPolicy.MapListIndex(DominationOwnParam(go, "%areapath%"),
                DominationOwnParam(go, "%sublooppath%"));

        private static bool IsDominationMapListCard(GameObject face, out int index, out bool locked)
        {
            index = -1; locked = false;
            if (face == null || !face.activeInHierarchy || face.name != "div") return false;
            var scroll = DominationMapScroll(face);
            var row = face.transform.parent;
            if (scroll == null || row == null || row.parent != scroll.content || row.name != "vl") return false;
            index = DominationMapListIndex(face);
            if (index < 0 || DominationMapListIndex(row.gameObject) != index) return false;
            var sprite = face.GetComponent<Image>()?.sprite?.name;
            locked = DominationMapPolicy.LockedMapCard(sprite);
            return locked || (DominationMapPolicy.OpenMapCard(sprite) && face.GetComponent<Selectable>() != null);
        }

        private static string ReadDominationMapListCard(GameObject face, int index, bool locked)
        {
            string title = Loc.Get("domination_map_list_number", index + 1);
            if (locked)
            {
                var conditions = AccessibleUiText.ReadParts(face).Where(DominationMapPolicy.OpensLater).Distinct().ToArray();
                return conditions.Length == 0 ? Loc.Get("domination_map_list_unavailable", title)
                    : title + "，" + string.Join("，", conditions);
            }
            var rate = face.GetComponentsInChildren<Image>(false)
                .FirstOrDefault(image => image != null && image.sprite?.name == "GUI_T_CompletionRate");
            if (rate != null)
            {
                string progress = string.Concat(rate.GetComponentsInChildren<Il2CppYgomSystem.UI.YgomTextAccessor>(false)
                    .Where(t => t != null).Select(t => LabelExtractor.StripRichText(t.text ?? "").Trim()));
                var fraction = DominationMapPolicy.MapListProgress(progress);
                if (fraction != null)
                {
                    var counts = fraction.Split('/');
                    title += "，" + Loc.Get("domination_map_list_progress", counts[0], counts[1]);
                }
            }
            return face.GetComponent<Selectable>()?.IsInteractable() == true ? title
                : Loc.Get("domination_map_list_unavailable", title);
        }

        private bool ClickDominationMapListCard(GameObject root, GameObject card)
        {
            if (_screenRoot != root || (!IsDominationMapListCard(card, out _, out bool locked) || locked || card.GetComponent<Selectable>()?.IsInteractable() != true)
                || GameStateTracker.CurrentScreen == GameScreen.Dialog) return false;
            RevealArenaItem(card);
            Canvas.ForceUpdateCanvases();
            var rect = card.transform.TryCast<RectTransform>();
            var system = EventSystem.current;
            if (rect == null || system == null) return false;
            var canvas = card.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var scroll = DominationMapScroll(card);
            var view = scroll != null ? scroll.viewport ?? scroll.GetComponent<RectTransform>() : null;
            if (view == null) return false;
            // The last banner can remain partly clipped even after scrolling.
            // Only dispatch from an exposed point that raycasts to this card,
            // never the surrounding scroll view or an adjacent menu action.
            foreach (float fraction in new[] { .5f, .8f, .94f, .22f, .07f })
            {
                var local = new Vector3(rect.rect.center.x, Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, fraction), 0);
                var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(local));
                if (!RectTransformUtility.RectangleContainsScreenPoint(view, point, camera)
                    || point.x < 0 || point.x >= Screen.width || point.y < 0 || point.y >= Screen.height) continue;
                var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
                system.RaycastAll(new PointerEventData(system) { position = point }, hits);
                if (hits.Count == 0) continue;
                var hit = hits[0].gameObject;
                if (hit == null || !hit.transform.IsChildOf(card.transform)) continue;
                var owner = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
                if (owner == null || !owner.transform.IsChildOf(card.transform)) continue;
                return Main.ClickViaHardwareMouse(point, "domination map chooser", requireForeground: true);
            }
            return false;
        }

        private static string ReadDominationMapListCard(GameObject go, int row, out bool canClick)
        {
            var selectable = go.GetComponent<Selectable>();
            var scope = go;
            // A native title or unlock caption can be a sibling of its hit
            // area. Never absorb a neighbouring card or another action.
            var parent = go.transform.parent;
            if (parent != null && parent.GetComponentsInChildren<Selectable>(false)
                .All(other => other == null || other.transform.IsChildOf(go.transform)))
                scope = parent.gameObject;
            var parts = AccessibleUiText.ReadParts(scope).Where(text => text != "?" && text != "???" && text != "—")
                .Distinct(StringComparer.Ordinal).ToArray();
            // Prefer an authored map number when visible as text; for an image-only
            // header the row number is explicitly a list position, never a map ID.
            string title = parts.FirstOrDefault(DominationMapPolicy.MapListNumber)
                ?? Loc.Get("domination_map_list_row", row);
            canClick = selectable != null && selectable.IsInteractable()
                && !parts.Any(DominationMapPolicy.OpensLater);
            var detail = parts.Where(text => text != title).ToArray();
            if (detail.Length != 0) title += "，" + string.Join("，", detail);
            if (!canClick && !detail.Any(DominationMapPolicy.OpensLater))
                title = Loc.Get("domination_map_list_unavailable", title);
            return title;
        }

        private void ApplyDominationMapSelect(GameObject root)
        {
            if (!DominationMapPolicy.MapListPage(root?.name)) return;
            var cards = root.GetComponentsInChildren<Image>(false).Where(image => image != null)
                .Select(image => image.gameObject).Where(go => IsDominationMapListCard(go, out _, out _))
                .GroupBy(DominationMapListIndex).Where(group => group.Count() == 1)
                .Select(group => group.Single()).ToArray();
            if (cards.Length == 0) return;
            var scroll = DominationMapScroll(cards[0]);
            _items.RemoveAll(it => it.Go != null && (it.Go == scroll?.gameObject
                || it.Go.GetComponentInParent<Scrollbar>() != null
                || cards.Any(card => it.Go.transform.IsChildOf(card.transform))
                || (it.Go.name == "div" && cards.Any(card => card.transform.IsChildOf(it.Go.transform)))));
            foreach (var item in _items)
            {
                string key = DominationMapPolicy.ButtonKey(item.Go?.name);
                if (key != null) item.Label = Loc.Get(key);
            }
            for (int i = 0; i < cards.Length; ++i)
            {
                var card = cards[i];
                if (!IsDominationMapListCard(card, out int index, out bool locked)) continue;
                string label = ReadDominationMapListCard(card, index, locked);
                _items.Insert(i, new ScreenItem
                {
                    Go = card,
                    RoomKey = "domination:map-select:" + index,
                    Label = label,
                    LiveLabel = () => IsDominationMapListCard(card, out int liveId, out bool liveLocked)
                        ? ReadDominationMapListCard(card, liveId, liveLocked) : label,
                    Type = locked ? ItemType.Information : ItemType.Button,
                    NativeAction = () =>
                    {
                        if (_screenRoot != root || !IsDominationMapListCard(card, out int liveId, out bool liveLocked)
                            || liveId != index)
                        { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                        if (liveLocked || card.GetComponent<Selectable>()?.IsInteractable() != true)
                        { ScreenReader.Say(ReadDominationMapListCard(card, liveId, liveLocked)); return; }
                        if (!ClickDominationMapListCard(root, card))
                            ScreenReader.Say(Loc.Get("screen_click_error"));
                    }
                });
                DebugLogger.Log(LogCategory.Handler, "DominationMapSelect", $"native map={index + 1} locked={locked} text={label}");
            }
        }
    }
}