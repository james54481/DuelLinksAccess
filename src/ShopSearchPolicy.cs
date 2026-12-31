using System.Linq;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Text;

namespace DuelLinksAccess
{
    internal static class ShopSearchPolicy
    {
        // The event AP product can be rendered even if its wrapper never sets isReady.
        // Accept native product names only, not prose, buttons, or a guessed title.
        internal static string NativeEventPotionName(string text)
        {
            string candidate = text?.Trim();
            if (string.IsNullOrWhiteSpace(candidate)) return null;
            string key = Key(candidate).ToUpperInvariant();
            return key is "AP回復藥水" or "AP回復藥水(小)" or
                "APRECOVERYPOTION" or "APRECOVERYPOTION(SMALL)" ? candidate : null;
        }

        internal static string NativeEventPotionPrice(string name, string nativePrice,
            IEnumerable<string> visiblePriceParts, string crystals, string undetermined)
        {
            string price = nativePrice?.Trim();
            // Preserve explicit native prices, including currencies or sold-out labels.
            if (!string.IsNullOrEmpty(price) && !IsBareAmount(price)) return price;

            string key = Key(name ?? "").ToUpperInvariant();
            // Only this regular AP product was verified as crystal-priced. Never
            // attach this currency to small potions or unrelated shops.
            if (key is not ("AP回復藥水" or "APRECOVERYPOTION")) return price;
            if (!string.IsNullOrEmpty(price)) return price + " " + crystals;

            // Some event rows render the observed 50 in a plain text control, with
            // the currency as an icon. Do not use arbitrary numbers elsewhere on the card.
            if (visiblePriceParts != null)
                foreach (string part in visiblePriceParts)
                    if (string.Equals(part?.Trim().Normalize(NormalizationForm.FormKC), "50", StringComparison.Ordinal))
                        return "50 " + crystals;

            return undetermined;
        }

        internal static string EventPurchaseButtonAmount(IEnumerable<string> parts, string unit)
        {
            string found = null;
            foreach (string part in parts)
            {
                string value = part?.Trim().Normalize(NormalizationForm.FormKC)
                    .TrimStart('□', '■', '◆', '◇', '\uFFFC').Trim();
                if (string.IsNullOrEmpty(value) || !uint.TryParse(value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out uint amount) || amount == 0) continue;
                string candidate = amount.ToString(CultureInfo.InvariantCulture) + " " + unit;
                if (found != null && found != candidate) return null;
                found = candidate;
            }
            return found;
        }

        internal static bool IsRegularEventPotion(string name) =>
            Key(name).ToUpperInvariant() is "AP回復藥水" or "APRECOVERYPOTION";

        internal static bool IsNativeSearch(string label) =>
            string.Equals(label?.Trim(), "文字搜尋", StringComparison.Ordinal)
            || string.Equals(label?.Trim(), "Text Search", StringComparison.OrdinalIgnoreCase);

        internal static bool IsNativeEmptyResult(string label) =>
            string.Equals(label?.Trim(), "沒有可顯示的商品", StringComparison.Ordinal);

        internal static string PurchaseAnnouncement(string instructions, string option) =>
            string.IsNullOrWhiteSpace(instructions) ? option : instructions.Trim() + " " + option;

        internal static string JoinPurchaseLabel(string quantity, string price)
        {
            quantity = quantity?.Trim();
            price = price?.Trim();
            if (string.IsNullOrEmpty(quantity)) return price;
            if (string.IsNullOrEmpty(price)) return quantity;
            if (price.StartsWith(quantity + " ", StringComparison.Ordinal)
                || string.Equals(price, quantity, StringComparison.Ordinal)) return price;
            return quantity + "。"+ price;
        }

        internal static string NativeProductTitle(string text, string loading, string unknown)
        {
            string title = text?.Trim();
            if (string.IsNullOrWhiteSpace(title) || title.Length > 160
                || string.Equals(title, loading, StringComparison.OrdinalIgnoreCase)
                || string.Equals(title, unknown, StringComparison.OrdinalIgnoreCase)
                || string.Equals(title, "Loading", StringComparison.OrdinalIgnoreCase)
                || string.Equals(title, "Loading...", StringComparison.OrdinalIgnoreCase)
                || string.Equals(title, "Button", StringComparison.OrdinalIgnoreCase)
                || !title.Any(char.IsLetter) || title.Contains("://")) return null;
            return title;
        }

        internal static string NativeBoundPrice(string price, bool isGem, int crystal,
            bool soldOut, string gems, string crystals, string soldOutLabel)
        {
            if (soldOut) return soldOutLabel;
            price = price?.Trim();
            if (isGem) return IsBareAmount(price) ? price + " " + gems : null;
            if (crystal > 0) return crystal.ToString(CultureInfo.InvariantCulture) + " " + crystals;
            // A bare number without the native currency flags is ambiguous.
            return !string.IsNullOrWhiteSpace(price) && !IsBareAmount(price) ? price : null;
        }

        internal static bool IsBareAmount(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            bool digit = false;
            foreach (char c in value.Trim())
            {
                if (char.IsDigit(c)) digit = true;
                else if (c != ',' && c != '，' && !char.IsWhiteSpace(c)) return false;
            }
            return digit;
        }

        internal static string ResolveSalePrice(bool crystalVisible, string crystalPrice, string price, string crystalUnit)
        {
            crystalPrice = crystalPrice?.Trim();
            price = price?.Trim();
            if (!crystalVisible || string.IsNullOrWhiteSpace(crystalUnit)) return price;
            // Honor an explicitly formatted legal-tender price if the crystal
            // container has no own amount, rather than calling dollars crystals.
            string amount = !string.IsNullOrEmpty(crystalPrice)
                ? crystalPrice : IsBareAmount(price) ? price : null;
            if (string.IsNullOrEmpty(amount)) return price;
            if (amount.IndexOf(crystalUnit, StringComparison.OrdinalIgnoreCase) >= 0) return amount;
            return IsBareAmount(amount) ? amount + " " + crystalUnit : price;
        }

        private static string Key(string value)
        {
            var result = new StringBuilder();
            foreach (char c in (value ?? "").Normalize(NormalizationForm.FormKC))
                if (!char.IsWhiteSpace(c)) result.Append(c);
            return result.ToString();
        }

        internal static int Find(int count, int current, bool next, string query, Func<int, string> title)
        {
            string needle = Key(query);
            if (needle.Length == 0 || count <= 0) return -1;
            int start = next && current >= 0 && current < count ? (current + 1) % count : 0;
            for (int step = 0; step < count; step++)
            {
                int i = (start + step) % count;
                if (Key(title(i)).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            return -1;
        }
    }
}
