using System.Collections.Generic;
using Il2CppYgomGame.Duel;
using Il2CppYgomGame.Menu;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    // Only invoked for an out-of-bounds UI hypothesis in a duel tutorial.
    // The game's own arrow must resolve the hit to its exact bound control.
    internal static class DuelTutorialUiPointer
    {
        internal static bool TryRoute(TutorialArrowViewController arrow, GameObject target, bool dispatch)
        {
            try
            {
                if (arrow == null || target == null) return false;
                var rect = target.GetComponent<RectTransform>();
                var canvas = target.GetComponentInParent<Canvas>();
                var root = canvas?.rootCanvas;
                var raycaster = target.GetComponentInParent<GraphicRaycaster>();
                var events = EventSystem.current;
                bool tutorial = DuelClient.GetTutorialWork() != null;
                bool ready = arrow.gameObject.activeInHierarchy && arrow.IsInputEnable();
                MelonLogger.Msg($"[TutorialUiPointer] target={target.name} path={DescribePath(target)} active={target.activeInHierarchy} enabled={ready} canvas={canvas?.name} root={root?.name} mode={root?.renderMode} rootCam={root?.worldCamera?.name} eventCam={raycaster?.eventCamera?.name} arrowCam={arrow.targetCamera?.name}");
                if (!TutorialArrowPolicy.CanRecoverDuelUi(tutorial, ready, arrow.isSwipe,
                    arrow.physicTarget != null || arrow.dispTarget != null,
                    target.activeInHierarchy && rect != null && canvas != null && events != null))
                    return false;

                var points = new List<Vector2>();
                AddRectPoints(rect, raycaster?.eventCamera, points);
                AddRectPoints(rect, root?.worldCamera, points);
                if (canvas != root) AddRectPoints(rect, canvas.worldCamera, points);
                if (arrow.targetCamera != null) AddRectPoints(rect, arrow.targetCamera, points);
                var marker = arrow.arrowObject;
                var markerRect = marker?.GetComponent<RectTransform>();
                if (marker?.activeInHierarchy == true && markerRect != null)
                {
                    var markerCanvas = marker.GetComponentInParent<Canvas>()?.rootCanvas;
                    if (markerCanvas != null)
                    {
                        var markerCam = markerCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                            ? null : markerCanvas.worldCamera;
                        var box = markerRect.rect;
                        var tip = markerRect.TransformPoint(new Vector3(box.center.x, box.yMin, 0));
                        var pos = RectTransformUtility.WorldToScreenPoint(markerCam, tip);
                        AddPoint(points, pos);
                        AddPoint(points, pos + new Vector2(0, -Screen.height * 0.025f));
                        AddPoint(points, pos + new Vector2(0, -Screen.height * 0.05f));
                    }
                }

                foreach (var point in points)
                {
                    var pointer = new PointerEventData(events)
                    {
                        position = point,
                        pressPosition = point,
                        button = PointerEventData.InputButton.Left,
                        pointerId = -1
                    };
                    bool registered = arrow.RegistPointerCurrentRaycast(pointer);
                    var hit = pointer.pointerCurrentRaycast.gameObject;
                    bool same = hit != null && (hit == target || hit.transform.IsChildOf(target.transform));
                    bool accepted = registered && same && arrow.IsCollider(pointer);
                    MelonLogger.Msg($"[TutorialUiPointer] point=({point.x:F0},{point.y:F0}) registered={registered} hit={hit?.name} same={same} accepted={accepted}");
                    if (!TutorialArrowPolicy.ShouldSendRecoveredUi(registered, same, accepted))
                        continue;
                    if (!dispatch) return false;
                    if (!target.activeInHierarchy || !arrow.IsInputEnable()) return false;

                    // Run the game's tutorial click path, not the separated
                    // handler or a keyboard command that bypasses the gate.
                    arrow.OnPointerClick(pointer);
                    MelonLogger.Msg("[TutorialUiPointer] submitted native tutorial click");
                    return true;
                }

                MelonLogger.Msg("[TutorialUiPointer] no verified point; no click sent");
            }
            catch (System.Exception ex)
            {
                MelonLogger.Msg($"[TutorialUiPointer] unable to resolve: {ex.Message}");
            }
            return false;
        }

        private static string DescribePath(GameObject target)
        {
            var path = new List<string>();
            var t = target.transform;
            while (t != null && path.Count < 8)
            {
                path.Add(t.name);
                t = t.parent;
            }
            return string.Join(" <- ", path);
        }

        private static void AddRectPoints(RectTransform rect, Camera camera, List<Vector2> points)
        {
            var box = rect.rect;
            AddRectPoint(rect, box.center, camera, points);
            AddRectPoint(rect, new Vector2(box.xMin + box.width * 0.25f, box.center.y), camera, points);
            AddRectPoint(rect, new Vector2(box.xMin + box.width * 0.75f, box.center.y), camera, points);
        }

        private static void AddRectPoint(RectTransform rect, Vector2 local, Camera camera, List<Vector2> points)
        {
            Vector3 world = rect.TransformPoint(local);
            if (camera != null && camera.WorldToScreenPoint(world).z <= 0) return;
            AddPoint(points, RectTransformUtility.WorldToScreenPoint(camera, world));
        }

        private static void AddPoint(List<Vector2> points, Vector2 point)
        {
            if (!TutorialArrowPolicy.IsWithinViewport(point.x, point.y, Screen.width, Screen.height)) return;
            if (points.Exists(p => (p - point).sqrMagnitude < 1f)) return;
            points.Add(point);
        }
    }
}