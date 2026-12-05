using System;
using System.Globalization;
using System.Text;

namespace DuelLinksAccess
{
    internal static class MaximumAtkTutorialPolicy
    {
        internal static bool IsStep(string banner, int lookPosition)
        {
            if (lookPosition != 4 || string.IsNullOrWhiteSpace(banner)) return false;
            var normalized = new StringBuilder(banner.Length);
            foreach (char c in banner)
                if (char.IsLetterOrDigit(c)) normalized.Append(char.ToUpperInvariant(c));
            return normalized.ToString() is "請查看MAXIMUMATK的數值" or "请查看MAXIMUMATK的数值"
                or "CHECKTHEMAXIMUMATKVALUE" or "CHECKTHEMAXIMUMATK";
        }

        internal static bool IsCard(bool local, int position, int index, int uid, int atk, uint commandMask)
            => local && position == 2 && index == 0 && uid > 0 && atk > 0 && commandMask == 0;

        internal static bool MatchesInspection(string expectedName, string displayedName, bool sameBinding, bool visible)
            => !string.IsNullOrWhiteSpace(expectedName)
                && string.Equals(expectedName, displayedName, StringComparison.Ordinal) && sameBinding && visible;

        internal static bool MatchesLabel(string label, int atk)
        {
            if (atk <= 0 || string.IsNullOrWhiteSpace(label)) return false;
            var trimmed = label.Trim();
            const string prefix = "MAXIMUM ATK";
            if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            var value = trimmed.Substring(prefix.Length).TrimStart(' ', '/', ':', '：');
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int amount)
                && amount == atk;
        }
    }
}
