using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Il2CppYgomGame.Shop;
using Il2CppYgomGame.Store;
using UnityEngine;

namespace DuelLinksAccess
{
    internal static class EventShopPriceBindings
    {
        private sealed class Bound
        {
            internal GeneralItem2 Item;
            internal GameObject Button;
            internal int Crystals;
        }
        private static readonly Dictionary<int, Bound> Prices = new();

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            var method = AccessTools.Method(typeof(GeneralItem2), nameof(GeneralItem2.SetButton),
                new[] { typeof(GameObject), typeof(PurchaseButtonParam) });
            if (method != null)
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(EventShopPriceBindings), nameof(Capture)));
        }

        // Observe the native button binding. Never invoke it or change its state.
        private static void Capture(GeneralItem2 __instance, GameObject __0, PurchaseButtonParam __1)
        {
            try
            {
                if (__instance == null || __0 == null) return;
                int key = __0.GetInstanceID();
                Prices.Remove(key);
                if (__1 == null || __1.isSoldOut || __1.isGem || __1.crystal <= 0) return;
                if (Prices.Count >= 256) Prices.Clear();
                Prices[key] = new Bound { Item = __instance, Button = __0, Crystals = __1.crystal };
            }
            catch (Exception e) { DebugLogger.Log(LogCategory.Handler, "ShopPrice", e.Message); }
        }

        internal static string Read(GeneralItem2 item, string unit)
        {
            if (item == null || !item.gameObject.activeInHierarchy) return null;
            try
            {
                var buttons = item.buyButtons;
                if (buttons == null) return null;
                var amounts = new List<string>();
                for (int i = 0; i < buttons.Count; ++i)
                {
                    var button = buttons[i];
                    if (button == null || !button.activeInHierarchy
                        || !button.transform.IsChildOf(item.transform)) continue;
                    if (Prices.TryGetValue(button.GetInstanceID(), out var bound)
                        && bound.Item == item && bound.Button == button)
                    {
                        amounts.Add(bound.Crystals.ToString(CultureInfo.InvariantCulture) + " " + unit);
                        DebugLogger.Log(LogCategory.Handler, "ShopPrice", "Read native crystal cost from purchase-button binding.");
                        continue;
                    }
                    // Read the rendered amount only from this product's actual buy button,
                    // including the store-specific text field if present.
                    var parts = AccessibleUiText.ReadParts(button);
                    var store = button.GetComponentInChildren<StorePurchaseButton>(false);
                    var priceText = store?._price;
                    if (priceText != null && priceText.gameObject.activeInHierarchy) parts.Add(priceText.text);
                    amounts.Add(ShopSearchPolicy.EventPurchaseButtonAmount(parts, unit));
                    DebugLogger.Log(LogCategory.Handler, "ShopPrice",
                        $"General item buy button: native binding unavailable; text field count={parts.Count}; amount resolved={amounts[^1] != null}");
                }
                return amounts.Count == 1 ? amounts[0] : null;
            }
            catch (Exception e) { DebugLogger.Log(LogCategory.Handler, "ShopPrice", e.Message); return null; }
        }
    }
}