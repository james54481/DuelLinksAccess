namespace DuelLinksAccess
{
    public static class ClaimRewardPolicy
    {
        public static bool SameNativeItem(string rowPath, string iconPath, string kind)
            => kind == "item" && rowPath == iconPath && EventGachaPolicy.IsReceiptRow(rowPath);

        public static bool IsConfirmation(string value)
            => value?.Trim() is "確定" or "OK";

        public static string SingleLabel(string textArea, string icon)
        {
            if (!EventGachaPolicy.TryUnitLabel(textArea, out string name, out long quantity)
                || !EventGachaPolicy.TryUnitLabel(icon, out string iconName, out long iconQuantity)
                || quantity <= 0 || quantity != iconQuantity
                || string.IsNullOrWhiteSpace(name) || name != iconName) return null;
            return name + " ×" + quantity.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static bool RemainingEntriesMatch(string reward, System.Collections.Generic.IEnumerable<string> entries)
        {
            foreach (string entry in entries)
                if (SingleLabel(reward, entry) == null) return false;
            return true;
        }

        public static bool TryReadExtras(string reward,
            System.Collections.Generic.IEnumerable<(string Label, bool ReadOnly)> entries, out string printedNumber)
        {
            printedNumber = null;
            foreach (var entry in entries)
            {
                if (SingleLabel(reward, entry.Label) != null) continue;
                string value = entry.Label?.Trim();
                // The native separate column is not necessarily the awarded
                // total. Retain its visible value without doing arithmetic.
                if (!entry.ReadOnly || printedNumber != null || !EventGachaPolicy.IsQuantity(value))
                    return false;
                printedNumber = value;
            }
            return true;
        }

        public static string ClaimWarning(string text)
        {
            var match = System.Text.RegularExpressions.Regex.Match(text ?? "",
                @"你無法同時獲得[^。\r\n]+。\s*請分別領取它們。");
            return match.Success ? match.Value.Replace("\r", " ").Replace("\n", " ") : null;
        }

        public static bool IsBulkResult(string text)
            => (text ?? "").Contains("已領取以下道具", System.StringComparison.Ordinal);

        public static string BulkRowLabel(string label, System.Collections.Generic.IEnumerable<string> rendered,
            System.Func<string, string, string> withSeparateNumber)
        {
            if (!EventGachaPolicy.TryUnitLabel(label, out string name, out long perRow)) return label;
            string printed = EventGachaPolicy.UniqueQuantity(rendered);
            if (perRow == 0)
                return long.TryParse(printed, out long actual) && actual > 0 ? name + " ×" + printed : name;
            // A visible one in the right column is a single reward entry,
            // not an extra item or a replacement for a bundle's quantity.
            return printed == "1" || printed == "UNKNOWN" ? label : withSeparateNumber(label, printed);
        }

        // Verified against the DSOD Mokuba unlock lifetime-mission receipt.
        public static string ProfileIconKey(int itemId, string label)
            => itemId == 7402 && IsGenericProfileIcon(label) ? "claim_icon_mokuba_dsod" : null;

        public static bool IsGenericProfileIcon(string label)
        {
            string value = label?.Trim();
            if (EventGachaPolicy.TryUnitLabel(value, out string itemName, out _)) value = itemName;
            return value is "圖示" or "Icon";
        }

        public static string KnownProfileIconLabel(string name, string nativeLabel)
            => EventGachaPolicy.TryUnitLabel(nativeLabel, out _, out long qty) && qty > 0
                ? name + " ×" + qty.ToString(System.Globalization.CultureInfo.InvariantCulture) : name;

        public static bool UseLegacyMissionReceipt(string root, bool hasNativeReceipt, bool isLottery,
            bool missionClaimRecently, bool bulkResult)
            => root == "HtjsonDialog" && hasNativeReceipt && !isLottery && (missionClaimRecently || bulkResult);

        public static bool CanCompact(string rootName, bool hasNativeReceiptItem, int rows, int confirmations, bool otherControls, bool isLottery)
            => rootName == "HtjsonDialog" && hasNativeReceiptItem && rows == 1 && confirmations == 1
                && !otherControls && !isLottery;
    }
}
