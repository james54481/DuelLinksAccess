using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Il2CppYgomGame.CardList;
using Il2CppYgomGame.Single;
using Il2CppYgomGame.Utility;
using UnityEngine;

namespace DuelLinksAccess
{
    internal static class TraderCostRows
    {
        private sealed class Binding
        {
            internal CardTraderInfoItemIcon Icon;
            internal CardGetterTraderItem Panel;
            internal int ItemId, Needed, Owned;
            internal bool Gold;
        }
        private static readonly Dictionary<int, Binding> Rows = new();


        private sealed class PanelModel
        {
            internal CardGetterTraderItem Panel;
            internal CardTraderInfoBase Info;
        }

        private static readonly Dictionary<int, PanelModel> Models = new();

        private static void Forget(CardGetterTraderItem __instance)
        {
            try { if (__instance != null) Models.Remove(__instance.GetInstanceID()); }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "TraderCost", ex.Message); }
        }

        private static void ObserveModel(CardGetterTraderItem __instance, CardTraderInfoBase __0)
        {
            try
            {
                if (__instance == null || __0 == null) return;
                if (Models.Count >= 32) Models.Clear();
                Models[__instance.GetInstanceID()] = new PanelModel { Panel = __instance, Info = __0 };
            }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "TraderCost", ex.Message); }
        }

        private static string DescribeModel(CardTraderInfoBase info, out bool complete, out bool shortfall, out int rowCount)
        {
            var parts = new List<string>();
            bool missing = false;
            bool gapFound = false;

            void Add(string name, int required, long? owned)
            {
                if (required <= 0) return;
                if (string.IsNullOrWhiteSpace(name))
                {
                    missing = true;
                    return;
                }
                if (owned is not long count || count < 0)
                {
                    missing = true;
                    parts.Add(Loc.Get("trader_cost_item", name, required) + ", " + Loc.Get("trader_owned_unknown"));
                    return;
                }
                string line = Loc.Get("trader_material_pair", name, required, count);
                if (count < required)
                {
                    gapFound = true;
                    line += Loc.Get("trader_material_shortfall", required - count);
                }
                parts.Add(line);
            }

            if (info.goldUse > 0)
                Add(Loc.Get("trader_material_gold"), info.goldUse, info.GoldPoss());

            var materials = info.itemParam;
            if (materials != null)
            {
                for (int i = 0; i < materials.Length; i++)
                {
                    var item = materials[i];
                    if (item == null || item.Length < 2) { missing = true; continue; }
                    int id = item[0], required = item[1];
                    if (required == 0) continue;
                    if (id <= 0 || required < 0) { missing = true; continue; }
                    string name = ItemUtil.GetName(id);
                    Add(name, required, TradeExecutionPolicy.ReadOwnedItem(id, x => ItemUtil.GetNum(x)));
                }
            }

            if (info.costCardUse > 0)
            {
                int mrk = info.costCardMrk;
                string name = mrk > 0 ? Il2CppYgomGame.Card.Content.Instance?.GetName(mrk) : null;
                Add(name, info.costCardUse, mrk > 0 ? info.CardPossAll() : (int?)null);
            }

            rowCount = parts.Count;
            complete = parts.Count > 0 && !missing;
            shortfall = gapFound;
            DebugLogger.Log(LogCategory.Handler, "TraderCost",
                $"Native cost model: items={materials?.Length ?? 0}, named rows={parts.Count}, complete={complete}");
            return parts.Count == 0 ? null : string.Join(". ", parts) + ".";
        }

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            var target = AccessTools.Method(typeof(CardGetterTraderItem), "setOneRewardItem",
                new[] { typeof(CardTraderInfoItemIcon), typeof(int), typeof(int), typeof(int), typeof(bool) });
            if (target == null) throw new InvalidOperationException("Native cost row binding unavailable");
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(TraderCostRows), nameof(Observe)));
            var model = AccessTools.Method(typeof(CardGetterTraderItem), "SetItem",
                new[] { typeof(CardTraderInfoBase), typeof(CardGetterViewController.MODE) });
            var clear = AccessTools.Method(typeof(CardGetterTraderItem), "ClearItem", Type.EmptyTypes);
            if (model != null && clear != null)
            {
                var forget = new HarmonyMethod(typeof(TraderCostRows), nameof(Forget));
                harmony.Patch(clear, prefix: forget);
                harmony.Patch(model, prefix: forget,
                    postfix: new HarmonyMethod(typeof(TraderCostRows), nameof(ObserveModel)));
            }

        }

        private static void Observe(CardGetterTraderItem __instance, CardTraderInfoItemIcon __0,
            int __1, int __2, int __3, bool __4)
        {
            try
            {
                if (__instance == null || __0 == null) return;
                if (Rows.Count >= 128) Rows.Clear();
                Rows[__0.GetInstanceID()] = new Binding
                { Icon = __0, Panel = __instance, ItemId = __1, Needed = __2, Owned = __3, Gold = __4 };
            }
            catch (Exception ex) { DebugLogger.Log(LogCategory.Handler, "TraderCost", ex.Message); }
        }

        internal static string Describe(CardGetterTraderItem panel, out bool complete, out bool shortfall)
        {
            complete = false;
            shortfall = false;
            if (panel == null || !panel.gameObject.activeInHierarchy) return null;
            if (Models.TryGetValue(panel.GetInstanceID(), out var model) && model.Panel == panel)
            {
                try
                {
                    string native = DescribeModel(model.Info, out complete, out shortfall, out int rowCount);
                    // Never claim an exhaustive cost if the active native panel still has extra charge rows.
                    int visibleCharges = 0;
                    foreach (var icon in panel.GetComponentsInChildren<CardTraderInfoItemIcon>(false))
                    {
                        var use = icon?.m_ItemUseNumText;
                        var own = icon?.m_ItemPossNumText;
                        if (use?.gameObject?.activeInHierarchy == true && own?.gameObject?.activeInHierarchy == true
                            && TryCount(use.text, out long charge) && charge > 0) visibleCharges++;
                    }
                    if (visibleCharges > rowCount) complete = false;
                    if (!string.IsNullOrEmpty(native)) return native;
                }
                catch (Exception ex)
                {
                    DebugLogger.Log(LogCategory.Handler, "TraderCost", $"Native model: {ex.Message}");
                }
                complete = false;
                shortfall = false;
            }

            var parts = new List<string>();
            bool missing = false;
            foreach (var icon in panel.GetComponentsInChildren<CardTraderInfoItemIcon>(false))
            {
                var use = icon?.m_ItemUseNumText;
                var own = icon?.m_ItemPossNumText;
                if (use?.gameObject?.activeInHierarchy != true || own?.gameObject?.activeInHierarchy != true) continue;
                if (!TryCount(use.text, out long needed) || !TryCount(own.text, out long owned))
                {
                    missing = true;
                    continue;
                }
                if (needed <= 0) continue;
                if (!Rows.TryGetValue(icon.GetInstanceID(), out var row) || row.Icon != icon || row.Panel != panel
                    || needed != row.Needed || owned != row.Owned)
                {
                    missing = true;
                    continue;
                }
                string name = row.Gold ? Loc.Get("trader_material_gold") : ItemUtil.GetName(row.ItemId);
                if (string.IsNullOrWhiteSpace(name))
                {
                    missing = true;
                    continue;
                }
                string part = Loc.Get("trader_material_pair", name, needed, owned);
                long gap = Math.Max(0, needed - owned);
                if (gap > 0) { shortfall = true; part += Loc.Get("trader_material_shortfall", gap); }
                parts.Add(part);
            }
            complete = parts.Count > 0 && !missing;
            return parts.Count == 0 ? null : string.Join(". ", parts) + ".";
        }

        private static bool TryCount(string text, out long count)
        {
            string clean = (LabelExtractor.StripRichText(text ?? "") ?? "")
                .Trim().Trim('/', '／').Replace(",", "").Replace("，", "").Trim();
            return long.TryParse(clean, NumberStyles.None, CultureInfo.InvariantCulture, out count);
        }
    }

    public partial class TicketExchangeHandler
    {
        private float _traderCostAnnounceAt;
        private int _traderCostVcId;
        private int _traderCostCard;
        private long _traderCostRarity;

        private bool IsTraderMaterialsMode() => GetModeName() is "CardTrader" or "TrChgKira2" or "TrChgKira3";

        private void QueueTraderMaterials(int mrk, long rarity)
        {
            _traderCostVcId = _vc.GetInstanceID();
            _traderCostCard = mrk;
            _traderCostRarity = rarity;
            _traderCostAnnounceAt = Time.unscaledTime + 0.25f;
        }

        private void PollTraderMaterials()
        {
            if (_traderCostAnnounceAt <= 0f || Time.unscaledTime < _traderCostAnnounceAt) return;
            _traderCostAnnounceAt = 0f;
            if (_vc != null && _vc.GetInstanceID() == _traderCostVcId && IsTraderMaterialsMode()
                && _vc.selList != null)
                foreach (var card in _vc.selList)
                    if (card.Mrk == _traderCostCard && card.Kirarity == _traderCostRarity)
                    {
                        AnnounceTraderMaterials(queued: true, includeHint: true);
                        break;
                    }
        }

        private bool AnnounceTraderMaterials(bool queued, bool includeHint = false)
        {
            if (!IsTraderMaterialsMode()) return false;
            string line;
            bool complete = false;
            bool shortfall = false;
            try
            {
                if ((_vc?.selList?.Count ?? 0) == 0)
                    line = Loc.Get("trader_material_no_selection");
                else
                {
                    line = TraderCostRows.Describe(_vc.rewardItem, out complete, out shortfall);
                    if (!complete) line = ((line ?? "") + " " + Loc.Get("trader_material_unknown")).Trim();
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "TraderCost", ex.Message);
                line = Loc.Get("trader_material_unknown");
            }
            if (includeHint && complete && !shortfall && _vc?.decideButton?.IsInteractable() == true)
                line += " " + Loc.Get("ticket_confirm_hint");
            if (queued) ScreenReader.SayQueued(line); else ScreenReader.Say(line);
            return true;
        }
    }
}
