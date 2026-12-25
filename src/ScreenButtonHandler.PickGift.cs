using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomGame.Htjson;
using Il2CppYgomGame.Utility;
using Il2CppYgomSystem.Utility;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static string PickGiftSource(GameObject root, bool preview = false)
        {
            if (root == null || root.name != "HtjsonPage") return null;
            try
            {
                var vc = root.GetComponent<Il2CppYgomSystem.UI.ViewController>();
                return vc?.Args != null && vc.Args.TryGetValue("src", out var src) && (preview ? PickGiftPolicy.Campaign(src?.ToString()) : PickGiftPolicy.Page(src?.ToString()))
                    ? src.ToString() : null;
            }
            catch { return null; }
        }

        private static Vector2 PickGiftPoint(GameObject go)
        {
            var rect = go.GetComponent<RectTransform>();
            if (rect == null) return new Vector2(-1000, -1000);
            var canvas = go.GetComponentInParent<Canvas>();
            return RectTransformUtility.WorldToScreenPoint(canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null, rect.TransformPoint(rect.rect.center));
        }

        private static (string Name, string Count, string Owned) ReadPickGift(GameObject go, GameObject root, GameObject[] peers = null)
        {
            string name = null, count = null, owned = null;
            for (var t = go.transform; t != null && t != root.transform; t = t.parent)
            {
                var scope = t.gameObject;
                if (peers != null && peers.Any(p => p != go && p.transform.IsChildOf(t))) break;
                if (scope.GetComponentsInChildren<Selectable>(false).Count(b => b.gameObject.name == "ButtonSet") > 1)
                    break;
                var parts = AccessibleUiText.ReadParts(scope);
                var widget = scope.GetComponentsInChildren<ItemWidget>(false).FirstOrDefault();
                if (widget != null)
                {
                    string candidate = LabelExtractor.StripRichText(widget.itemName?.text ?? "").Trim();
                    if (!string.IsNullOrWhiteSpace(candidate) && !LabelExtractor.IsPlaceholderText(candidate)) name ??= candidate;
                    count ??= PickGiftPolicy.Count(widget.itemNumber?.text);
                }
                if (name == null && peers != null)
                {
                    var cards = scope.GetComponentsInChildren<CardWidget>(false).Where(c => c != null && c.loaded
                        && !c.iid.IsError() && c.iid.GetCategory().ToString() == "CARD" && c.iid.GetMrk() > 0).ToArray();
                    if (cards.Length == 1) name = CardFormatter.GetName(cards[0].iid.GetMrk());
                }
                var counts = parts.Select(PickGiftPolicy.Count).Where(n => n != null).Distinct().ToArray();
                if (counts.Length == 1) count ??= counts[0];
                owned ??= parts.FirstOrDefault(p => Regex.IsMatch(p, @"^(?:擁有數量|持有數量|Owned)\s*[:：]", RegexOptions.IgnoreCase));

                var parameters = scope.GetComponent<HtjsonNode>()?.GetReplaceParam();
                if (parameters != null)
                {
                    foreach (string key in new[] { "%itempath%", "%datapath%", "%sublooppath%" })
                    {
                        if (!parameters.TryGetValue(key, out var p)) continue;
                        string path = p?.ToString();
                        if (string.IsNullOrEmpty(path) || !path.StartsWith("Logbo.Select.", StringComparison.Ordinal) || path.Length > 180) continue;
                        string itemName = NativeRewardName.FromPath(path + ".id") ?? NativeRewardName.FromPath(path + ".item.id");
                        if (string.IsNullOrWhiteSpace(itemName)) continue;
                        name ??= itemName;
                        long n = ClientWork.getLongByJsonPath(path + ".count", -1);
                        if (n < 1) n = ClientWork.getLongByJsonPath(path + ".item.count", -1);
                        if (n > 0 && n <= 10000000) count ??= n.ToString("N0");
                    }
                }
                var sprites = scope.GetComponentsInChildren<Image>(false).Select(i => i.sprite?.name)
                    .Concat(scope.GetComponentsInChildren<RawImage>(false).Select(i => i.texture?.name))
                    .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToArray();
                var ids = sprites.Select(GateCostPolicy.ItemId).Where(i => i.HasValue).Distinct().ToArray();
                if (ids.Length == 1)
                {
                    string spriteName = LabelExtractor.StripRichText(ItemUtil.GetName(ids[0].Value) ?? "").Trim();
                    if (!string.IsNullOrWhiteSpace(spriteName)) name ??= spriteName;
                }
                if (name == null)
                {
                    var keys = sprites.Select(RewardIdentityPolicy.SpriteKey).Where(k => k != null).Distinct().ToArray();
                    if (keys.Length == 1) name = Loc.Get(keys[0]);
                }
                if (Main.DebugMode && t == go.transform)
                    DebugLogger.Log(LogCategory.Handler, "PickGift", $"option={go.name} sprites={string.Join(",", sprites)} native={name ?? "-"} count={count ?? "-"}");
                if (name != null && count != null && owned != null) break;
            }
            return (name, count, owned);
        }

        private string ApplyPickGift(GameObject root)
        {
            var campaign = PickGiftSource(root, preview: true);
            if (campaign == null) return null;
            var parts = AccessibleUiText.ReadParts(root);
            int day = PickGiftPolicy.Today(parts);
            if (day < 1) return ApplyPickGiftPreview(root, campaign, parts);
            var source = PickGiftSource(root);
            if (source == null) return null;
            var options = _items.Where(i => i.Go != null && i.Go.name == "ButtonSet" && i.Go.transform.IsChildOf(root.transform))
                .Select(i => (Item: i, Center: PickGiftPoint(i.Go)))
                .Where(x => x.Center.x >= 0 && x.Center.x < Screen.width && x.Center.y >= 0 && x.Center.y < Screen.height).ToArray();
            var row = PickGiftPolicy.ActiveRow(options.Select(o => (o.Center.x, o.Center.y)).ToArray(), Screen.height * 0.045f);
            if (row.Length == 0) return null;
            var today = new List<ScreenItem>();
            for (int col = 0; col < row.Length; ++col)
            {
                var item = options[row[col]].Item;
                var target = item.Go;
                var data = ReadPickGift(target, root);
                var backup = PickGiftPolicy.ObservedDayOne(source, day, col, row.Length, parts);
                string name = data.Name ?? (backup.NameKey == null ? null : Loc.Get(backup.NameKey));
                string count = data.Count ?? backup.Count;
                item.Label = Loc.Get("pick_gift_option", col + 1, name ?? Loc.Get("pick_gift_unknown"), count ?? "UNKNOWN");
                if (data.Owned != null) item.Label += "，" + data.Owned;
                if (name == null || count == null)
                    item.Type = ItemType.Information;
                else
                    item.NativeAction = () =>
                    {
                        if (PickGiftSource(root) != source || PickGiftPolicy.Today(AccessibleUiText.ReadParts(root)) != day
                            || !ClickDomination(root, target, null))
                            ScreenReader.Say(Loc.Get("screen_click_error"));
                    };
                today.Add(item);
                DebugLogger.Log(LogCategory.Handler, "PickGift", $"day={day} choice={col + 1} {item.Label}");
            }
            // The later days are previews, not today's claim choices.
            _items.RemoveAll(i => i.Go != null && i.Go.name == "ButtonSet" && i.Go.transform.IsChildOf(root.transform));
            _items.InsertRange(0, today);
            return Loc.Get("pick_gift_help", day);
        }
    }
}
