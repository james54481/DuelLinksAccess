using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelLinksAccess
{
    internal static class DuelRoomPickerPolicy
    {
        internal static bool Supported(string path) => path == "Room.CreatePage.data.category.reg.list.wait"
            || path == "Room.CreatePage.data.category.reg.list.limit"
            || path == "Room.CreatePage.data.category.reg.list.people"
            || path == "Room.CreatePage.data.category.room.list.entry_rule";

        internal static bool OptionsBelongToField(string field, IReadOnlyList<string> labels)
        {
            if (!Supported(field) || labels == null || labels.Count == 0
                || labels.Any(string.IsNullOrWhiteSpace)) return false;
            if (field == "Room.CreatePage.data.category.reg.list.wait")
                return labels.SequenceEqual(new[] { "100", "210", "600" }, StringComparer.Ordinal);
            if (field == "Room.CreatePage.data.category.reg.list.people")
            {
                // Native page allows up to 50 members; the observed room list
                // starts at 2. A timer list must never pass this people check.
                var numbers = labels.Select(x => int.TryParse(x, out int n) ? n : -1).ToArray();
                return numbers.Length > 1 && numbers[0] == 2 && numbers[^1] <= 50
                    && numbers.SequenceEqual(Enumerable.Range(2, numbers.Length));
            }
            return labels.Distinct(StringComparer.Ordinal).Count() == labels.Count;
        }

        internal static bool Matches(string field, IReadOnlyList<string> nativeLabels,
            IReadOnlyList<string> renderedLabels)
            => OptionsBelongToField(field, nativeLabels) && renderedLabels != null
                && nativeLabels.Count > 0 && nativeLabels.Count == renderedLabels.Count
                && nativeLabels.All(x => !string.IsNullOrWhiteSpace(x))
                && nativeLabels.Distinct(StringComparer.Ordinal).Count() == nativeLabels.Count
                && nativeLabels.SequenceEqual(renderedLabels, StringComparer.Ordinal);

        internal static int UniqueCandidate(IReadOnlyList<bool> candidates)
        {
            int result = -1;
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i]) { if (result >= 0) return -1; result = i; }
            return result;
        }

        internal static string Label(string nativeLabel, bool selected) => selected
            ? Loc.Get("deck_auto_selected", nativeLabel) : nativeLabel;
    }
}
