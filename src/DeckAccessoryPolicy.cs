using System;
using System.Collections.Generic;

namespace DuelLinksAccess
{
    internal static class DeckAccessoryPolicy
    {
        internal static bool Picker(string screen, string mode)
            => screen == "Customize" && (mode == "Sleeve" || mode == "Mat");

        internal static bool TryId(string raw, out int id)
            => int.TryParse(raw, out id) && id > 0
                && string.Equals(raw, id.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        internal static bool TabReady(bool filterChanged, bool targetSelected,
            bool nativeEmptyConfirmed, bool verifiedRows)
            => filterChanged && targetSelected && (nativeEmptyConfirmed || verifiedRows);

        internal static bool NameUsable(string name, string id)
            => !string.IsNullOrWhiteSpace(name) && name != id
                && !name.StartsWith("沒有對應", StringComparison.Ordinal)
                && !name.StartsWith("No corresponding", StringComparison.OrdinalIgnoreCase);

        internal static int MarkedIndex(int count, IReadOnlyList<int> direct, int closest, int page)
        {
            bool Valid(int i) => i >= 0 && i < count;
            if (direct.Count != 0) return direct.Count == 1 && Valid(direct[0]) ? direct[0] : -1;
            return Valid(closest) && closest == page ? closest : -1;
        }

        internal static int ChooseReportedIndex(int count, int saved, int preview, bool dirty,
            out bool pending, out bool previewOnly)
        {
            pending = false;
            previewOnly = false;
            bool hasSaved = saved >= 0 && saved < count;
            bool hasPreview = preview >= 0 && preview < count;
            if (!dirty) return hasSaved ? saved : -1;
            // During a saveable change the marker can still identify A;
            // the centered accessory is B, pending until the user saves.
            if (!hasPreview) return -1;
            pending = hasSaved && saved != preview;
            previewOnly = !hasSaved;
            return preview;
        }

        internal static string WithoutCategory(string name, bool sleeve)
        {
            string template = Loc.Get(sleeve ? "accessory_sleeve" : "accessory_mat", "\u001f");
            int marker = template.IndexOf('\u001f');
            string prefix = marker > 0 ? template.Substring(0, marker) : "";
            if (prefix.Length > 0 && name.StartsWith(prefix, StringComparison.Ordinal)
                && name.Length > prefix.Length) return name.Substring(prefix.Length).Trim();
            if (sleeve && name.StartsWith("Card Sleeves: ", StringComparison.OrdinalIgnoreCase))
                return name.Substring("Card Sleeves: ".Length).Trim();
            return name;
        }

        internal static List<string> Catalog(IEnumerable<string> nativeOrder, ICollection<string> boundIds)
        {
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in nativeOrder)
                if (TryId(raw, out _) && seen.Add(raw)) ids.Add(raw);
            // An unrelated or unfiltered list must not replace the observed grid.
            if (boundIds.Count == 0) return new List<string>();
            foreach (string id in boundIds)
                if (!seen.Contains(id)) return new List<string>();
            return ids;
        }
    }
}
