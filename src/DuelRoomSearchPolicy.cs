using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class DuelRoomSearchPolicy
    {
        internal static string Row(string path)
        {
            var m = Regex.Match(path ?? "", @"^\$?\.?((?:Room\.SearchPage\.data\.list\.[0-9]+))(?:\.|$)");
            return m.Success ? m.Groups[1].Value : null;
        }
        internal static string Filter(string path)
        {
            var m = Regex.Match(path ?? "", @"^\$?\.?((?:Room\.SearchPage\.f_data\.category\.[0-9]+\.list\.[0-9]+))(?:\.|$)");
            return m.Success ? m.Groups[1].Value : null;
        }
        internal static bool SearchPage(string path) => Regex.IsMatch(path ?? "",
            @"^\$?\.?Room\.SearchPage\.(data|f_data)(?:\.|$)");
        internal static bool IsSpectatorId(string label)
        {
            string value = Regex.Replace((label ?? "").Trim(), @"\s+", "");
            return value == "您可以輸入觀戰者ID" || value == "可以輸入觀戰者ID"
                || value == "輸入觀戰者ID" || value == "觀戰者ID"
                || value.Equals("EnterSpectatorID", System.StringComparison.OrdinalIgnoreCase)
                || value.Equals("YoucanenteraspectatorID", System.StringComparison.OrdinalIgnoreCase);
        }
        internal static string IdLabelKey(bool spectator) => spectator ? "room_spectator_id_field" : "room_id_field";
        internal static string IdSearchKey(bool spectator) => spectator ? "room_spectator_id_search" : "room_search_idbutton";
        internal static string EntryKey(bool spectator) => spectator ? "room_spectator_entry" : "room_search_join";

        internal static bool SameTarget(string expected, string current) =>
            !string.IsNullOrWhiteSpace(expected) && expected == current;
        internal static bool CardRectangle(float width, float height, float infoWidth, float infoHeight,
            int distinctRooms, bool ownsExpectedRoom) => infoWidth > 0 && infoHeight > 0
                && width >= infoWidth * 3 && height >= infoHeight * 2
                && distinctRooms == 1 && ownsExpectedRoom;
        internal static string Summary(string title, string members) => string.IsNullOrWhiteSpace(title) ? null
            : string.IsNullOrWhiteSpace(members) ? title : title + "，" + members;
    }
}
