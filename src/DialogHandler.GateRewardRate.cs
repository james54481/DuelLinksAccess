using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Menu;
using Il2CppYgomSystem.UI;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private void TidyGateRewardRateItems(GameObject root)
        {
            try
            {
                var managers = ViewControllerManager.namedManager;
                if (root == null || managers == null || !managers.TryGetValue("content", out var manager)
                    || manager?.GetStackTopViewController()?.gameObject?.name != "Gate") return;
                var vc = root.GetComponent<PullDownViewController>();
                if (vc?.entrys == null || vc.entrys.Length == 0) return;
                var entries = vc.entrys.ToArray();
                if (entries.Any(e => e == null || e.name != "PullDownEntryRewardRate(Clone)")) return;
                var ids = new HashSet<int>(entries.Select(e => e.GetInstanceID()));
                _items.RemoveAll(i => i.Go != null && (i.Go == root
                    || (i.Go.name == "PullDownEntry(Clone)" && !ids.Contains(i.Go.GetInstanceID()))));
                foreach (var item in _items.Where(i => i.Go != null && ids.Contains(i.Go.GetInstanceID())))
                {
                    var entry = item.Go;
                    item.Label = GateRewardRateLabel(entry, true);
                    item.LiveLabel = () => GateRewardRateLabel(entry);
                }
            }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "GateRewardRate", ex.Message); }
        }

        private static string GateRewardRateLabel(GameObject entry, bool trace = false)
        {
            try
            {
                float X(RectTransform rect) =>
                    entry.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center)).x;
                var texts = entry.GetComponentsInChildren<Text>(true)
                    .Where(t => t != null && t.enabled && t.gameObject.activeInHierarchy)
                    .Select(t => (Text: LabelExtractor.StripRichText(t.text)?.Trim(), X: X(t.rectTransform)))
                    .Where(t => !string.IsNullOrEmpty(t.Text)).ToArray();
                var rates = texts.Select(t => Regex.Match(t.Text, @"^[xX×]\s*([0-9]+)$"))
                    .Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct().ToArray();
                var images = entry.GetComponentsInChildren<Image>(true)
                    .Where(i => i != null && i.enabled && i.gameObject.activeInHierarchy && i.sprite != null)
                    .ToArray();
                var icons = images.Select(i => (Asset: i.overrideSprite?.name ?? i.sprite.name, X: X(i.rectTransform)))
                    .Concat(entry.GetComponentsInChildren<RawImage>(true)
                        .Where(i => i != null && i.enabled && i.gameObject.activeInHierarchy && i.texture != null)
                        .Select(i => (Asset: i.texture.name, X: X(i.rectTransform)))).ToArray();
                var costs = GateCostPolicy.RewardCosts(
                    icons.Select(i => (Id: GateCostPolicy.ItemId(i.Asset), i.X))
                        .Where(i => i.Id.HasValue).Select(i => (i.Id.Value, i.X)), texts);
                if (trace && Main.DebugMode)
                    DebugLogger.Log(LogCategory.Handler, "GateRewardRate",
                        $"texts=[{string.Join(" | ", texts.Select(t => $"{t.Text}@{t.X:0.0}"))}], "
                        + $"icons=[{string.Join(" | ", icons.Select(i => $"{i.Asset}@{i.X:0.0}"))}], "
                        + $"costs=[{string.Join(" | ", costs.Select(c => $"{c.Id}:{c.Quantity}"))}]");
                string label = Loc.Get("gate_reward_rate_heading",
                    rates.Length == 1 ? rates[0] : Loc.Get("gate_reward_rate_unknown"));
                var spoken = new List<string>();
                foreach (var (id, quantity) in costs)
                {
                    string name = null;
                    if (id > 0)
                        try { name = LabelExtractor.StripRichText(Il2CppYgomGame.Utility.ItemUtil.GetName(id)); }
                        catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "GateRewardRate", ex.Message); }
                    spoken.Add(Loc.Get("gate_reward_rate_cost",
                        string.IsNullOrWhiteSpace(name) ? Loc.Get("gate_reward_rate_item_unknown") : name,
                        quantity));
                }
                label = Loc.Get("gate_reward_rate_option", label, spoken.Count > 0
                    ? string.Join(Loc.Get("gate_reward_rate_joiner"), spoken)
                    : Loc.Get("gate_reward_rate_cost_unknown"));
                bool selected = images.Any(i => i.gameObject.name == "Check" && i.sprite.name == "GUI_T_ComCheckmark2");
                return selected ? Loc.Get("deck_auto_selected", label) : label;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "GateRewardRate", ex.Message);
                return Loc.Get("gate_reward_rate_cost_unknown");
            }
        }
    }
}
