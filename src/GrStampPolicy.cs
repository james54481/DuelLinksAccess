using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DuelLinksAccess
{
    internal static class GrStampPolicy
    {
        internal static bool IsPage(string screen, string source, string target) =>
            screen == "HtjsonPage" && source == "cwork://Stamp.result.htjson" && target == "Stamp.result.cwork";

        // The observed seven-tile board is arranged in columns of two, three, and two.
        // Match by visible position, not Unity's traversal order. Y increases upward.
        // Return an empty mapping rather than attaching wrong numbers to a different layout.
        internal static int[] Order(IReadOnlyList<(float X, float Y)> points)
        {
            if (points == null || points.Count != 7 || points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y)))
                return Array.Empty<int>();
            var x = Enumerable.Range(0, 7).OrderBy(i => points[i].X).ToArray();
            float leftGap = points[x[2]].X - points[x[1]].X;
            float rightGap = points[x[5]].X - points[x[4]].X;
            float maxSpread = Math.Max(points[x[1]].X - points[x[0]].X,
                Math.Max(points[x[4]].X - points[x[2]].X, points[x[6]].X - points[x[5]].X));
            if (Math.Min(leftGap, rightGap) <= Math.Max(0.01f, maxSpread * 2))
                return Array.Empty<int>();
            var left = x.Take(2).OrderByDescending(i => points[i].Y).ToArray();
            var center = x.Skip(2).Take(3).OrderByDescending(i => points[i].Y).ToArray();
            var right = x.Skip(5).OrderByDescending(i => points[i].Y).ToArray();
            if (points[center[0]].Y <= Math.Max(points[left[0]].Y, points[right[0]].Y)
                || points[center[1]].Y >= Math.Min(points[left[0]].Y, points[right[0]].Y)
                || points[center[1]].Y <= Math.Max(points[left[1]].Y, points[right[1]].Y)
                || points[center[2]].Y >= Math.Min(points[left[1]].Y, points[right[1]].Y))
                return Array.Empty<int>();
            return new[] { left[0], center[0], right[0], left[1], center[1], right[1], center[2] };
        }

        internal static string Quantity(string text)
        {
            var m = Regex.Match(text?.Trim() ?? "", @"^[xX×]\s*([1-9][0-9]*)$");
            return m.Success ? m.Groups[1].Value : null;
        }
    }
}
