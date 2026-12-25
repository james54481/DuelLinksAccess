using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelLinksAccess
{
    internal static class DuelRoomModePolicy
    {
        private static readonly string[] Rules = { "飛速決鬥", "超速決鬥", "飆風決鬥", "角色牌組對戰" };
        private static readonly string[] Types = { "普通", "分數戰鬥" };

        internal static bool IsTitle(string text) => Rules.Contains(text, StringComparer.Ordinal)
            || Types.Contains(text, StringComparer.Ordinal);

        internal static string Kind(IReadOnlyList<string> titles, bool roomOwner)
        {
            if (!roomOwner || titles == null) return null;
            if (titles.SequenceEqual(Rules, StringComparer.Ordinal)) return "rules";
            if (titles.SequenceEqual(Types, StringComparer.Ordinal)) return "types";
            return null;
        }

        internal static string Title(IEnumerable<string> parts)
        {
            var names = parts.Where(IsTitle).Distinct(StringComparer.Ordinal).ToArray();
            return names.Length == 1 ? names[0] : null;
        }

        internal static string Label(string title, string description, bool selected, bool includeDescription)
        {
            string status = Loc.Get(selected ? "deck_auto_selected" : "deck_auto_not_selected", title);
            return includeDescription && !string.IsNullOrWhiteSpace(description)
                ? status + "。 " + description : status;
        }
    }
}
