using System;
using System.Text.RegularExpressions;
using System.Globalization;

namespace DuelLinksAccess
{
    internal static class DuelQuestPolicy
    {
        internal static int? Score(string text)
        {
            var m = Regex.Match(text ?? "", @"^\s*(?:SCORE\s*[-:：－]?\s*)?(\d+)\s*$", RegexOptions.IgnoreCase);
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
        }

        internal static (int From, int To)? Floors(string text)
        {
            var m = Regex.Match(text ?? "", @"^\s*([A-Z]?)\s*(\d+)\s*(?:>|→|＞|～|~|-)\s*([A-Z]?)\s*(\d+)\s*$", RegexOptions.IgnoreCase);
            if (!m.Success || !string.Equals(m.Groups[1].Value, m.Groups[3].Value, StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(m.Groups[2].Value, out int from) || !int.TryParse(m.Groups[4].Value, out int to))
                return null;
            return (from, to);
        }

        internal static int? Quantity(string text)
        {
            var m = Regex.Match(text ?? "", @"^\s*(?:[xX×]\s*)?(\d+)\s*$");
            return m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > 0 ? n : null;
        }

        internal static bool CanConfirm(bool active, bool interactable, bool activeSprite, bool ownsHit)
            => active && interactable && activeSprite && ownsHit;
    }
}