using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private void AddGrStampAccessibility(GameObject root)
        {
            if (root == null || root.name != "HtjsonPage") return;
            try
            {
                var vc = root.GetComponent<Il2CppYgomSystem.UI.ViewController>();
                if (vc?.Args == null
                    || !vc.Args.TryGetValue("src", out var source)
                    || !vc.Args.TryGetValue("target", out var target)
                    || !GrStampPolicy.IsPage(root.name, source?.ToString(), target?.ToString()))
                    return;

                var tiles = _items.Where(i => i.Go != null && i.Go.activeInHierarchy
                    && i.Type == ItemType.Button && i.Go.name == "ButtonSet").ToArray();
                var points = tiles.Select(i => {
                    var rect = i.Go.GetComponent<RectTransform>();
                    if (rect == null) return (float.NaN, float.NaN);
                    var center = root.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                    return (center.x, center.y);
                }).ToArray();
                int[] order = GrStampPolicy.Order(points);
                if (order.Length != tiles.Length || order.Length == 0)
                {
                    // Still distinguish real stamp tiles from unrelated controls, but do not number them.
                    foreach (var tile in tiles)
                        if (tile.Label == "Button") tile.Label = Loc.Get("gr_stamp_tile");
                    return;
                }

                int start = _items.FindIndex(i => tiles.Contains(i));
                _items.RemoveAll(i => tiles.Contains(i));
                for (int index = 0; index < order.Length; index++)
                {
                    var tile = tiles[order[index]];
                    int number = index + 1;
                    string original = tile.Label;
                    tile.LiveLabel = () => GrStampTileLabel(tile.Go, number, original);
                    tile.Label = tile.LiveLabel();
                    _items.Insert(start + index, tile);
                }
            }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "GrStamp", ex.Message); }
        }

        private static string GrStampTileLabel(GameObject go, int number, string original)
        {
            string label = Loc.Get("gr_stamp_number", number);
            try
            {
                if (go == null || !go.activeInHierarchy) return label;
                var parts = AccessibleUiText.ReadParts(go);
                var ids = go.GetComponentsInChildren<Image>(false)
                    .Where(image => image != null && image.isActiveAndEnabled && image.color.a > 0)
                    .Select(image => GateCostPolicy.ItemId(image.sprite?.name))
                    .Where(id => id.HasValue).Select(id => id.Value).Distinct().ToArray();
                string reward = ids.Length == 1
                    ? LabelExtractor.StripRichText(Il2CppYgomGame.Utility.ItemUtil.GetName(ids[0])) : null;
                if (string.IsNullOrWhiteSpace(reward) && !string.IsNullOrWhiteSpace(original)
                    && original != "Button" && original != "ButtonSet" && !int.TryParse(original, out _)
                    && GrStampPolicy.Quantity(original) == null)
                    reward = original;
                var quantities = parts.Select(GrStampPolicy.Quantity).Where(q => q != null).Distinct().ToArray();
                if (!string.IsNullOrWhiteSpace(reward)) label += "，" + reward;
                if (quantities.Length == 1) label += "，" + Loc.Get("gr_stamp_quantity", quantities[0]);
            }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "GrStamp", ex.Message); }
            return label;
        }
    }
}
