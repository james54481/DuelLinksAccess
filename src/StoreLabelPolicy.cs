using System;
namespace DuelLinksAccess
{
    public static class StoreLabelPolicy
    {
        public static bool IsBack(string screen, string nativeName, string label)
            => screen == "Store" && (nativeName == "BackButton" || nativeName == "Back"
                || string.Equals(label?.Trim(), "Back", StringComparison.OrdinalIgnoreCase));
        public static bool IsScrollbar(string screen, string nativeName, bool nativeScrollbar)
            => screen == "Store" && (nativeScrollbar || nativeName == "Scrollbar");
        public static bool IsRedundantTerm(string screen, string nativeName, string label, bool verifiedLegalLink)
            => verifiedLegalLink && screen == "Store" && nativeName == "term"
                && string.Equals(label?.Trim(), "使用條款", StringComparison.Ordinal);
        public static bool IsLegalLink(string screen, string nativeName, string label)
            => screen == "Store" && nativeName == "LinkButton(Clone)(Clone)"
                && string.Equals(label?.Trim(), "Link Button(Clone)", StringComparison.Ordinal);
    }
}