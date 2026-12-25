using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Il2CppYgomSystem.Htjson;

namespace DuelLinksAccess
{
    // Diagnostics only: record native UI roles on the exact chooser; do not click or alter state.
    internal static class DominationMapTrace
    {
        private const string Tag = "DominationMapTrace";
        private const string Area = "Event.DuelDomination.data.map_select.target.area.";
        internal static void Dump()
        {
            try
            {
                if (!Main.DebugMode || GameStateTracker.CurrentScreen == GameScreen.Dialog) return;
                var root = GameObject.Find("RouletteSelect");
                if (root == null || !root.activeInHierarchy ||
                    !root.GetComponentsInChildren<HtjsonNode>(false).Any(n =>
                        n != null && n.replaceParam != null && n.replaceParam.TryGetValue("%areapath%", out var p)
                        && p?.ToString() == Area)) return;
                DebugLogger.Log(LogCategory.Handler, Tag, $"BEGIN width={Screen.width} height={Screen.height}");
                var traced = new HashSet<int>();
                void Describe(GameObject target)
                {
                    for (var t = target?.transform; t != null && t.IsChildOf(root.transform); t = t.parent)
                    {
                        var go = t.gameObject;
                        if (!traced.Add(go.GetInstanceID())) continue;
                        var components = go.GetComponents<Component>().Where(c => c != null)
                            .Select(c => c.GetIl2CppType().Name);
                        var rect = t.TryCast<RectTransform>();
                        var canvas = go.GetComponentInParent<Canvas>();
                        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                            ? canvas.worldCamera : null;
                        var center = rect == null ? default
                            : RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                        var uiImage = go.GetComponent<Image>();
                        var texImage = go.GetComponent<RawImage>();
                        var selectable = go.GetComponent<Selectable>();
                        var node = go.GetComponent<HtjsonNode>();
                        var text = go.GetComponent<Il2CppYgomSystem.UI.YgomTextAccessor>()?.text
                            ?? go.GetComponent<Text>()?.text ?? "";
                        text = LabelExtractor.StripRichText(text).Replace('\r',' ').Replace('\n',' ');
                        if (text.Length > 140) text = text.Substring(0, 140);
                        var keys = new List<string>();
                        foreach (string key in new[] { "%areapath%", "%basepath%", "%mapid%", "%areaid%", "%focus%", "%currentarea%", "%datapath%", "%sublooppath%", "%btnpath%" })
                        {
                            if (node?.replaceParam == null || !node.replaceParam.TryGetValue(key, out var val)) continue;
                            string entry = val?.ToString() ?? "";
                            if (entry.Length < 160 && !entry.Contains("://")) keys.Add(key + "=" + entry);
                        }
                        string role = go.GetComponent<ButtonWidget>() != null ? " ButtonWidget" : "";
                        DebugLogger.Log(LogCategory.Handler, Tag, $"id={go.GetInstanceID()} parent={t.parent?.gameObject.GetInstanceID()} "
                            + $"name={go.name} center={center.x:F0},{center.y:F0} wh={rect?.rect.width:F0},{rect?.rect.height:F0} "
                            + $"types={string.Join(",", components)}{role} ui={uiImage?.sprite?.name} raw={texImage?.texture?.name} "
                            + $"selectable={selectable != null}:{selectable?.IsInteractable()} text={text} keys={string.Join("|", keys)}");
                    }
                }

                var eventSystem = EventSystem.current;
                if (eventSystem != null)
                {
                    // Read-only column samples over the card list, including the
                    // partially visible bottom card. Coordinates are never clicked.
                    for (int row = 4; row <= 18; ++row)
                    {
                        var pos = new Vector2(Screen.width * 0.5f, Screen.height * row / 20f);
                        var data = new PointerEventData(eventSystem) { position = pos };
                        var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
                        eventSystem.RaycastAll(data, hits);
                        if (hits.Count == 0 || hits[0].gameObject == null) continue;
                        var hit = hits[0].gameObject;
                        if (!hit.transform.IsChildOf(root.transform)) continue;
                        var owner = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
                        DebugLogger.Log(LogCategory.Handler, Tag, $"sample={row}/20 hit={hit.GetInstanceID()} click={owner?.GetInstanceID()}");
                        Describe(hit);
                    }
                }
                foreach (var scroll in root.GetComponentsInChildren<ScrollRect>(false))
                {
                    Describe(scroll.gameObject);
                    Describe(scroll.content?.gameObject);
                    DebugLogger.Log(LogCategory.Handler, Tag, $"scroll={scroll.gameObject.GetInstanceID()} "
                        + $"content={scroll.content?.gameObject.GetInstanceID()} viewport={scroll.viewport?.gameObject.GetInstanceID()}");
                    if (scroll.content == null) continue;
                    foreach (var leaf in scroll.content.GetComponentsInChildren<RectTransform>(false).Take(160))
                        if (leaf.GetComponent<Graphic>() != null || leaf.GetComponent<HtjsonNode>() != null)
                            Describe(leaf.gameObject);
                }
                DebugLogger.Log(LogCategory.Handler, Tag, "END");
            }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, Tag, "Dump failed: " + ex.Message); }
        }
    }
}