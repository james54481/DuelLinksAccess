using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomGame.Htjson;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static IEnumerable<(GameObject Go, string Text)> PickGiftTextNodes(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Il2CppYgomSystem.UI.YgomTextAccessor>(false))
                if (t != null && t.gameObject.activeInHierarchy)
                    yield return (t.gameObject, LabelExtractor.StripRichText(t.text ?? "").Trim());
            foreach (var t in root.GetComponentsInChildren<Text>(false))
                if (t != null && t.gameObject.activeInHierarchy)
                    yield return (t.gameObject, LabelExtractor.StripRichText(t.text ?? "").Trim());
        }

        private static GameObject PickGiftBottomButton(GameObject root)
        {
            var labels = PickGiftTextNodes(root).Where(t => PickGiftPolicy.NextLabel(t.Text)
                && PickGiftPoint(t.Go).y >= 0 && PickGiftPoint(t.Go).y <= Screen.height * 0.24f)
                .Select(t => t.Go).Distinct().ToArray();
            foreach (var label in labels)
            {
                for (var t = label.transform; t != null && t != root.transform; t = t.parent)
                {
                    var go = t.gameObject;
                    var widget = go.GetComponent<ButtonWidget>();
                    if (widget?.button != null && widget.button.gameObject.activeInHierarchy && widget.button.IsInteractable())
                        return widget.button.gameObject;
                    var selectable = go.GetComponent<Selectable>();
                    if (selectable != null && selectable.IsInteractable()) return go;
                    // ButtonSet sometimes holds a sibling label and a single selectable.
                    if (go.name == "ButtonSet")
                    {
                        var candidates = go.GetComponentsInChildren<Selectable>(false)
                            .Where(s => s != null && s.IsInteractable()).ToArray();
                        if (candidates.Length == 1) return candidates[0].gameObject;
                    }
                }
            }
            var known = FindAdvanceButtonInChildren(root);
            if (known != null && PickGiftPoint(known).y >= 0 && PickGiftPoint(known).y <= Screen.height * 0.24f
                && known.name.ToLowerInvariant().Contains("next")) return known;
            // Some visible labels are siblings of the selectables. Require a
            // single active control with its centre at the original label.
            if (labels.Length == 0) return null;
            var nearby = root.GetComponentsInChildren<Selectable>(false).Where(s => s != null && s.IsInteractable())
                .Select(s => s.gameObject).Where(go => labels.Any(l =>
                    Vector2.Distance(PickGiftPoint(go), PickGiftPoint(l)) < Screen.height * 0.035f))
                .Distinct().ToArray();
            return nearby.Length == 1 ? nearby[0] : null;
        }

        private string ApplyPickGiftPreview(GameObject root, string source, List<string> parts)
        {
            int day = parts.Select(PickGiftPolicy.PreviewDay).FirstOrDefault(d => d > 1);
            if (day == 0) return null;
            var next = PickGiftBottomButton(root);
            var heading = PickGiftTextNodes(root).FirstOrDefault(t => PickGiftPolicy.PreviewDay(t.Text) == day).Go;
            var nodes = new List<GameObject>();
            if (heading != null)
            {
                float top = PickGiftPoint(heading).y;
                float bottom = PickGiftTextNodes(root).Where(t => PickGiftPolicy.DayLabel(t.Text))
                    .Select(t => PickGiftPoint(t.Go).y).Where(y => y < top && y >= 0).DefaultIfEmpty(top - Screen.height * 0.25f).Max();
                bool InPreview(GameObject go)
                {
                    var point = PickGiftPoint(go);
                    return point.x > 0 && point.x < Screen.width && point.y < top && point.y > bottom;
                }
                var targets = root.GetComponentsInChildren<Selectable>(false)
                    .Where(b => b != null && b.gameObject != next && b.gameObject.name == "ButtonSet" && InPreview(b.gameObject))
                    .Select(b => b.gameObject).Distinct().ToArray();
                if (targets.Length < 2)
                    targets = root.GetComponentsInChildren<ItemWidget>(false).Where(w => w != null && InPreview(w.gameObject))
                        .Select(w => w.gameObject)
                        .Concat(root.GetComponentsInChildren<CardWidget>(false).Where(w => w != null && InPreview(w.gameObject)
                            && w.GetComponentInParent<ItemWidget>() == null).Select(w => w.gameObject)).Distinct().ToArray();
                var rows = PickGiftPolicy.ActiveRow(targets.Select(o => { var v = PickGiftPoint(o); return (v.x, v.y); }).ToArray(),
                    Screen.height * 0.05f);
                nodes.AddRange(rows.Select(i => targets[i]));
            }

            // Only the original bottom action is clickable on this page.
            _items.RemoveAll(i => i.Go != null && i.Go.transform.IsChildOf(root.transform));
            if (next != null)
            {
                _items.Insert(0, new ScreenItem { Go = next, Type = ItemType.Button, Label = Loc.Get("pick_gift_next"),
                    NativeAction = () =>
                    {
                        if (PickGiftSource(root, preview: true) != source || PickGiftBottomButton(root) != next ||
                            !AccessibleUiText.ReadParts(root).Any(t => PickGiftPolicy.PreviewDay(t) == day)
                            || !ClickDomination(root, next, null))
                            ScreenReader.Say(Loc.Get("screen_click_error"));
                    } });
            }

            bool observed = PickGiftPolicy.ObservedPreview(source, day, parts) && (nodes.Count == 0 || nodes.Count == 3);
            var peers = nodes.ToArray();
            for (int i = 0; i < (observed ? 3 : nodes.Count); i++)
            {
                var go = i < nodes.Count ? nodes[i] : root;
                var data = go != root ? ReadPickGift(go, root, peers) : default;
                string name = data.Name;
                string count = data.Count;
                if (observed)
                {
                    name ??= Loc.Get(i == 0 ? "pick_gift_r_jewel" : i == 1 ? "pick_gift_unknown_card" : "pick_gift_r_ticket");
                    count ??= i == 0 ? "200" : i == 2 ? "1" : null;
                }
                string label = Loc.Get("pick_gift_preview_item", i + 1, name ?? Loc.Get("pick_gift_unknown"));
                if (count != null) label += "，" + Loc.Get("pick_gift_preview_count", count);
                _items.Add(new ScreenItem { Go = go, Type = ItemType.Information, Label = label });
                DebugLogger.Log(LogCategory.Handler, "PickGiftPreview", $"day={day} {label}");
            }
            if (_items.Count == 0)
                _items.Add(new ScreenItem { Go = root, Type = ItemType.Information, Label = Loc.Get("pick_gift_preview_no_next", day) });
            DebugLogger.Log(LogCategory.Handler, "PickGiftPreview", $"day={day} bound={nodes.Count} next={next?.name ?? "(not found)"}");
            return Loc.Get(next == null ? "pick_gift_preview_no_next" : "pick_gift_preview_help", day);
        }
    }
}
