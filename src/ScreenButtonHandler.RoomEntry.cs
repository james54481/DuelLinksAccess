using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static RectTransform RoomCard(GameObject root, GameObject info, string expectedRow)
        {
            var icon = info?.transform.TryCast<RectTransform>();
            if (icon == null || root == null || expectedRow == null) return null;
            for (var t = info.transform.parent; t != null && t != root.transform; t = t.parent)
            {
                var rows = t.GetComponentsInChildren<HtjsonNode>(false)
                    .Select(node => DuelRoomSearchData.Path(node.gameObject, root, false))
                    .Where(path => path != null).Distinct().ToArray();
                // Never broaden from one card to the whole list.
                if (rows.Length > 1) return null;
                var rect = t.TryCast<RectTransform>();
                if (rect != null && DuelRoomSearchPolicy.CardRectangle(rect.rect.width, rect.rect.height,
                    icon.rect.width, icon.rect.height, rows.Length, rows.Contains(expectedRow))) return rect;
            }
            return null;
        }

        private void OpenRoomEntry(GameObject root, GameObject info, string row, string expectedLink)
        {
            if (_screenRoot != root || !LabelExtractor.IsAlive(info) || !info.activeInHierarchy
                || DuelRoomSearchData.Path(info, root, false) != row
                || !DuelRoomSearchPolicy.SameTarget(expectedLink, DuelRoomSearchData.Target(row, false)))
            { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
            try
            {
                var card = RoomCard(root, info, row);
                if (card == null) { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
                RevealArenaItem(card.gameObject);
                Canvas.ForceUpdateCanvases();
                if (!LabelExtractor.IsAlive(info) || DuelRoomSearchData.Path(info, root, false) != row
                    || !DuelRoomSearchPolicy.SameTarget(expectedLink, DuelRoomSearchData.Target(row, false)))
                { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                var system = EventSystem.current;
                if (system == null) return;
                var canvas = card.GetComponentInParent<Canvas>();
                var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                var point = RectTransformUtility.WorldToScreenPoint(camera, card.TransformPoint(card.rect.center));
                if (point.x < 0 || point.x >= Screen.width || point.y < 0 || point.y >= Screen.height)
                { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
                var pointer = new PointerEventData(system) { position = point, pressPosition = point,
                    button = PointerEventData.InputButton.Left, pointerId = -1, eligibleForClick = true };
                var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
                system.RaycastAll(pointer, hits);
                if (hits.Count == 0) { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
                var hit = hits[0];
                var target = hit.gameObject;
                // Use only the foremost hit. An overlay, another room or the i
                // icon must never be bypassed to reach a card underneath it.
                if (target == null || !target.transform.IsChildOf(card.transform)
                    || target == info || target.transform.IsChildOf(info.transform))
                { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                var clickOwner = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                bool parentOwner = clickOwner != null && card.transform.IsChildOf(clickOwner.transform)
                    && clickOwner.transform.IsChildOf(root.transform)
                    && clickOwner.GetComponentsInChildren<HtjsonNode>(false)
                        .Select(node => DuelRoomSearchData.Path(node.gameObject, root, false))
                        .Where(path => path != null).Distinct().SequenceEqual(new[] { row });
                if (clickOwner == null || (!clickOwner.transform.IsChildOf(card.transform) && !parentOwner)
                    || clickOwner == info || clickOwner.transform.IsChildOf(info.transform))
                { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
                var hitRow = DuelRoomSearchData.Path(target, root, false);
                if (hitRow != null && hitRow != row)
                { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                pointer.pointerCurrentRaycast = hit;
                pointer.pointerPressRaycast = hit;
                pointer.pointerPress = clickOwner;
                ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(clickOwner, pointer, ExecuteEvents.pointerClickHandler);
                DebugLogger.Log(LogCategory.Handler, "RoomEntry", $"Opened native card target for {row}");
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "RoomEntry", ex.GetType().Name);
                ScreenReader.Say(Loc.Get("screen_click_error"));
            }
        }
    }
}
