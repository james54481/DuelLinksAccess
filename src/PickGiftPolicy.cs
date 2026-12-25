using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class PickGiftPolicy
    {
        internal static bool Page(string source) =>
            Regex.IsMatch(source ?? "", @"^cwork://Logbo\.Select\.page[0-9]+$");

        internal static bool Campaign(string source) =>
            Regex.IsMatch(source ?? "", @"^cwork://Logbo\.Select\.[A-Za-z0-9_.]+$");

        internal static int PreviewDay(string label)
        {
            var m = Regex.Match(label ?? "", @"^(?:明日禮物\s*[（(]\s*第\s*([0-9]+)\s*天\s*[）)]|Tomorrow.s Gift\s*\(\s*Day\s+([0-9]+)\s*\))",
                RegexOptions.IgnoreCase);
            return m.Success && int.TryParse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, out int day)
                && day > 1 ? day : 0;
        }

        internal static bool NextLabel(string label)
            => (label ?? "").Trim() is "下一個" or "下一步" or "Next" or "NEXT";

        internal static bool DayLabel(string label)
            => Regex.IsMatch(label ?? "", @"^(?:第\s*[0-9]+\s*天|Day\s+[0-9]+)$", RegexOptions.IgnoreCase);

        internal static bool ObservedPreview(string source, int day, IEnumerable<string> parts)
            => Campaign(source) && day == 2 && parts.Any(l => Regex.IsMatch(l ?? "", @"^12/27/2026\s+22:59\s*截止$"));

        internal static int Today(IEnumerable<string> labels)
        {
            foreach (var label in labels)
            {
                var m = Regex.Match(label ?? "", @"^(?:今日禮物\s*[（(]\s*第\s*([0-9]+)\s*天\s*[）)]|Today.s Gift\s*\(\s*Day\s+([0-9]+)\s*\))",
                    RegexOptions.IgnoreCase);
                if (m.Success && int.TryParse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, out int day) && day > 0)
                    return day;
            }
            return 0;
        }

        internal static int[] ActiveRow(IReadOnlyList<(float X, float Y)> candidates, float tolerance)
        {
            if (candidates.Count < 2 || tolerance <= 0) return Array.Empty<int>();
            float highest = candidates.Max(p => p.Y);
            var row = Enumerable.Range(0, candidates.Count).Where(i => highest - candidates[i].Y <= tolerance)
                .OrderBy(i => candidates[i].X).ToArray();
            if (row.Length < 2 || row.Length > 5) return Array.Empty<int>();
            for (int i = 1; i < row.Length; ++i)
                if (candidates[row[i]].X - candidates[row[i - 1]].X < tolerance) return Array.Empty<int>();
            return row;
        }

        internal static string Count(string text)
        {
            var m = Regex.Match((text ?? "").Trim(), @"^[×xX]?\s*([1-9][0-9]*(?:,[0-9]{3})*)$");
            return m.Success ? m.Groups[1].Value : null;
        }

        internal static (string NameKey, string Count) ObservedDayOne(string source, int day, int column,
            int columns, IEnumerable<string> labels)
        {
            // Backup for this observed edition only; never carry the same
            // sequence into another campaign or the next login day.
            if (source != "cwork://Logbo.Select.page4064" || day != 1 || columns != 3 ||
                !labels.Any(l => Regex.IsMatch(l ?? "", @"^12/27/2026\s+22:59\s*截止$")))
                return default;
            return column switch
            {
                0 => ("pick_gift_gems", "40"),
                1 => ("pick_gift_skill_chips", "10"),
                2 => ("pick_gift_gate_keys", "2,000"),
                _ => default
            };
        }
    }
}
