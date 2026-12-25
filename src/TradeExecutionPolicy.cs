namespace DuelLinksAccess
{
    public enum TradeAvailability { Available, SoldOut, Unavailable }

    public static class TradeExecutionPolicy
    {
        // Observed native identity of the stacked-card inventory tile.
        internal static bool IsRegularInventory(bool list, int itemId, int groupId, long rarityId)
            => list && itemId == 0 && groupId == -1 && rarityId == 1;

        internal static bool CanOpenTraderList(bool carouselReady, bool centeredIsList, bool sameItem)
            => carouselReady && centeredIsList && sameItem;

        internal static string TraderListLabel(bool isInventory, long rareId)
            => isInventory ? "trader_regular_inventory" : rareId switch
            {
                2 => "trader_glossy_list",
                3 => "trader_prismatic_list",
                _ => "trader_generic_list",
            };

        internal static string TraderUpgradeLabel(string mode) => mode switch
        {
            "TrChgKira2" => "trader_glossy_list",
            "TrChgKira3" => "trader_prismatic_list",
            _ => null,
        };

        public static TradeAvailability Availability(bool? soldOut, bool? unchangeable, bool? materialsAvailable)
        {
            if (soldOut == true) return TradeAvailability.SoldOut;
            return soldOut == false && unchangeable == false && materialsAvailable == true
                ? TradeAvailability.Available : TradeAvailability.Unavailable;
        }

        public static long? ReadOwnedItem(int itemId, System.Func<int, long> readCount)
        {
            if (itemId <= 0 || readCount == null) return null;
            try
            {
                long count = readCount(itemId);
                return count >= 0 ? count : (long?)null;
            }
            catch { return null; }
        }

        internal static bool TryReadBoxChipCostLine(string useText, string ownedText, out int required, out long owned)
        {
            required = -1;
            owned = -1;
            string use = (useText ?? "").Trim().TrimEnd('/', '／').Trim();
            string balance = (ownedText ?? "").Trim().TrimStart('/', '／').Trim();
            const string digits = @"^(?:[0-9]+|[0-9]{1,3}(?:[,，][0-9]{3})+)$";
            if (!System.Text.RegularExpressions.Regex.IsMatch(use, digits)
                || !System.Text.RegularExpressions.Regex.IsMatch(balance, digits)) return false;
            if (!int.TryParse(use.Replace(",", "").Replace("，", ""), out int cost) || cost <= 0
                || !long.TryParse(balance.Replace(",", "").Replace("，", ""), out long count)) return false;
            required = cost;
            owned = count;
            return true;
        }

        public static bool CanOpenBoxChipPicker(bool selectedOfferMatches, bool active, bool interactable)
            => selectedOfferMatches && active && interactable;

        public static bool CanClick(
            int expectedItemId,
            int actualItemId,
            bool buttonActive,
            bool buttonInteractable)
        {
            return expectedItemId > 0
                && actualItemId == expectedItemId
                && buttonActive
                && buttonInteractable;
        }
    }
}
