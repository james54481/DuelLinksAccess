using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class DuelRoomLabelPolicy
    {
        internal static string Page(string path)
        {
            var match = Regex.Match(path ?? "", @"^\$?\.?Room\.(CreatePage|SearchPage)\.data(?:\.|$)");
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static string Field(string path)
        {
            var match = Regex.Match(path ?? "", @"^\$?\.?((?:Room\.CreatePage\.data\.category\.[A-Za-z0-9_]+\.list\.[A-Za-z0-9_]+))(?:\.|$)");
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static string Render(string title, string value, bool change, bool? enabled)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            title = title.Trim();
            if (enabled.HasValue) return Loc.Get(enabled.Value ? "room_switch_on" : "room_switch_off", title);
            if (change) title = Loc.Get("room_change_field", title);
            return string.IsNullOrWhiteSpace(value) || value.Trim() == title
                ? title : Loc.Get("room_field_value", title, value.Trim());
        }

        internal static string UniqueSwitchTitle(System.Collections.Generic.IEnumerable<string> texts)
        {
            var labels = texts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())
                .Where(x => x != "開" && x != "關" && x != "ON" && x != "OFF"
                    && x != "On" && x != "Off" && x != "Toggle")
                .Distinct(StringComparer.Ordinal).ToArray();
            return labels.Length == 1 ? labels[0] : null;
        }
    }
}
