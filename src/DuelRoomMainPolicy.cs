using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class DuelRoomMainPolicy
    {
        internal static bool Page(string path) => Regex.IsMatch(path ?? "",
            @"^\$?\.?Room\.(MainPage|Main\.free)\.data(?:\.|$)");
        internal static string Summary(string table, string left, string right) =>
            Loc.Get("room_table_summary", string.IsNullOrWhiteSpace(table) ? Loc.Get("room_table_unknown") : table,
                string.IsNullOrWhiteSpace(left) ? Loc.Get("room_empty_seat") : left,
                string.IsNullOrWhiteSpace(right) ? Loc.Get("room_empty_seat") : right);
        internal static bool EmptyComment(string text, string nativeEmpty) => string.IsNullOrWhiteSpace(text)
            || text == nativeEmpty || Regex.IsMatch(text.Trim(), @"^[.・…\s]+$");
        internal static bool Tab(string text) => text == "對戰" || text == "重溫" || text == "成員";
        internal const string RoomRecord = "決鬥室決鬥記錄", PersonalRecord = "與你決鬥的記錄";
        internal static bool MemberCategory(string text) => text == RoomRecord || text == PersonalRecord;
        internal static bool MemberRecordPath(string text) => Regex.IsMatch(text ?? "",
            @"^\$?\.?Room\.Main\.member\.data\.category\.list\.[01]$");
        internal static string MemberRowPath(string text)
        {
            var match = Regex.Match(text ?? "",
                @"^\$?\.?(Room\.Main\.member\.data\.category\.list\.[01]\.body\.\d+)(?:\.|$)");
            return match.Success ? match.Groups[1].Value : "";
        }

        internal static bool Count(string value, out int count) =>
            int.TryParse(value?.Trim(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out count) && count >= 0;

        internal static (int? wins, int? losses) MemberCounts(string[] tokens)
        {
            int? Find(string label)
            {
                for (int i = 0; i < tokens.Length; i++)
                {
                    var text = tokens[i]?.Trim() ?? "";
                    var m = Regex.Match(text, @"(?:^|[\s，,／/])(?:" + label +
                        @")(?:利|北)?(?:次數)?\s*[:：]?\s*(\d+)(?=\D|$)");
                    if (m.Success && Count(m.Groups[1].Value, out int prefix)) return prefix;
                    m = Regex.Match(text, @"(?:^|[\s，,／/])(\d+)\s*(?:" + label +
                        @")(?:利|北)?(?:次)?(?=$|[\s，,／/])");
                    if (m.Success && Count(m.Groups[1].Value, out int suffix)) return suffix;
                    if (i + 1 < tokens.Length && Regex.IsMatch(text, @"^(?:" + label +
                        @")(?:利|北)?(?:次數)?[:：]?$") && Count(tokens[i+1], out int split)) return split;
                }
                return null;
            }
            return (Find("勝"), Find("敗"));
        }

        internal static bool? SelectedTab(bool interactable, int total, int disabled) =>
            total == 3 && disabled == 1 ? !interactable : null;
        internal static string ReplayRowPath(string path)
        {
            var match = Regex.Match(path ?? "", @"^\$?\.?(Room\.Main\.replay\.data\.list\.[0-9]{1,9})(?:\..+)?$");
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static bool ReplayRowsMatch(string expectedPath, string currentPath, string expectedTitle,
            string currentTitle, string expectedTime, string currentTime) =>
            !string.IsNullOrWhiteSpace(expectedTitle) && expectedPath != null && expectedPath == currentPath
                && expectedTitle == currentTitle && expectedTime == currentTime;

        internal static bool ReplayCardReady(int previous, int current, int expected, int last) =>
            current > 0 && current == last
                && (expected > 0 ? current == expected : current != previous);

        internal static string ReplayAction(string native, string share, string save, bool uniqueButton)
        {
            if ((native == "分享" || native == "Share") && native == share) return "room_replay_share";
            if ((native == "儲存" || native == "保存" || native == "Save") && native == save) return "room_replay_save";
            if (uniqueButton && (share == "分享" || share == "Share") && string.IsNullOrWhiteSpace(save))
                return "room_replay_share";
            return null;
        }

        internal static bool SameAction(string previous, string current) =>
            !string.IsNullOrWhiteSpace(previous) && previous == current;
    }
}
