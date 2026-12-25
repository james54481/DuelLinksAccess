using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DuelLinksAccess
{
    internal static class GateCostPolicy
    {
        internal static int? ItemId(string sprite)
        {
            var m = Regex.Match(sprite ?? "", @"^ItemA([0-9]{4})$");
            return m.Success && int.TryParse(m.Groups[1].Value, out int id) && id > 0 ? id : null;
        }
        // Positions are local to one native reward-rate row and increase left to right.
        internal static (int Id, string Quantity)[] RewardCosts(
            IEnumerable<(int Id, float X)> icons, IEnumerable<(string Text, float X)> labels)
        {
            var orderedIcons = icons.Distinct().OrderBy(i => i.X).ToArray();
            var blocks = labels.Distinct().OrderBy(t => t.X)
                .Select(t => (Values: RewardQuantities(t.Text), t.X))
                .Where(t => t.Values.Length > 0).ToArray();
            var quantityList = new List<string>();
            foreach (var block in blocks) quantityList.AddRange(block.Values);
            var quantities = quantityList.ToArray();
            if (quantities.Length == 0) return Array.Empty<(int, string)>();
            // Two icons with a shared text block are paired only when that block carries
            // separate icon markers and exactly as many quantities as the native icon list.
            bool separate = blocks.Length == orderedIcons.Length
                && blocks.All(b => b.Values.Length == 1)
                && blocks.Select((b, i) => b.X > orderedIcons[i].X
                    && (i + 1 == orderedIcons.Length || b.X < orderedIcons[i + 1].X)).All(x => x);
            bool markedGroup = blocks.Length == 1 && blocks[0].Values.Length > 1;
            bool unambiguous = quantities.Length == orderedIcons.Length
                && orderedIcons.Select(i => i.X).Distinct().Count() == orderedIcons.Length
                && (quantities.Length == 1 || separate || markedGroup);
            return quantities.Select((q, i) => (unambiguous ? orderedIcons[i].Id : 0, q)).ToArray();
        }

        private static string[] RewardQuantities(string text)
        {
            text = text?.Trim() ?? "";
            if (Regex.IsMatch(text, @"^(?:□\s*)?[0-9]+(?:,[0-9]{3})*$"))
                return new[] { text.TrimStart('□').Trim() };
            if (!Regex.IsMatch(text, @"^(?:□\s*[0-9]+(?:,[0-9]{3})*\s*)+$"))
                return Array.Empty<string>();
            return Regex.Matches(text, @"□\s*([0-9]+(?:,[0-9]{3})*)")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        }

        internal static bool Counts(string left, string right, out int required, out int owned)
        {
            required = owned = 0;
            left = left?.Trim(); right = right?.Trim();
            return Regex.IsMatch(left ?? "", @"^[0-9]+$")
                && Regex.IsMatch(right ?? "", @"^/[0-9]+$")
                && int.TryParse(left, out required) && int.TryParse(right.Substring(1), out owned);
        }
    }
}
