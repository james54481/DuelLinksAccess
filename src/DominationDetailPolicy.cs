using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    public static class DominationDetailPolicy
    {
        // Seed only native rows observed opening a support dialog. All other
        // rows are learned from the real dialog response to the user's action.
        public static bool SupportEntry(string path, string name) =>
            (path, name?.Trim()) is
                ("Event.DuelDomination.data.top.area.1009.duelist.0", "艾希莉")
                or ("Event.DuelDomination.data.top.area.1017.duelist.0", "龍可");

        public static bool SupportObservation(int sourceRoot, int observedRoot, float age)
            => sourceRoot != 0 && sourceRoot == observedRoot && age >= 0f && age <= 3f;

        public static bool SupportTitle(string title)
            => title?.Trim() == "支援效果" || string.Equals(title?.Trim(), "Support Effect", StringComparison.OrdinalIgnoreCase);

        public static string SupportBody(IEnumerable<string> parts)
        {
            var labels = parts.Select(p => p?.Trim()).Where(p => !string.IsNullOrEmpty(p)).ToArray();
            if (!labels.Any(SupportTitle)) return null;
            string body = string.Join("，", labels.Where(p => !SupportTitle(p) && p != "關閉"
                && !p.Equals("Close", StringComparison.OrdinalIgnoreCase))
                .Select(p => p.TrimEnd('。', '．')).Where(p => p.Length > 0).Distinct());
            return body.Length > 0 ? body : null;
        }

        public const string Rewards = "Event.DuelDomination.data.top.pointreward.target";
        public static int Tab(string label) => label switch
        {
            "攻佔地圖獎勵" => 0,
            "攻佔區域獎勵" => 1,
            _ => -1
        };
        public static bool RewardRow(string path, int tab)
            => (tab == 0 || tab == 1) && Regex.IsMatch(path ?? "",
                "^" + Regex.Escape(Rewards) + @"\.tab\." + tab + @"\.list\.[0-9]+\.items\.[0-9]+$");
        public static string RewardGroup(string row)
            => row == null ? null : row.Substring(0, row.LastIndexOf(".items.", StringComparison.Ordinal));
        public static string Count(IEnumerable<string> parts, long nativeCount)
        {
            var numbers = parts.Where(p => Regex.IsMatch(p ?? "", @"^(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)$"))
                .Distinct().ToArray();
            return numbers.Length == 1 ? numbers[0] : nativeCount > 0 && nativeCount <= 1000000
                ? nativeCount.ToString() : null;
        }
        public static string RemovePlaybackPrefix(string label)
            => Regex.Replace((label ?? "").Trim(), @"^(?:(?:播放|Play)\s*[:：]\s*)+",
                "", RegexOptions.IgnoreCase).Trim();
        public static bool StoryEntry(string path)
            => Regex.IsMatch(path ?? "", @"^Album\.data\.slist\.[0-9]+\.scenario\.[0-9]+\.list\.[0-9]+$");
        public static bool MainStory(string label)
            => (label ?? "").Trim().TrimStart('▼','▲','▾','▸',' ').Trim() == "主劇情";
        public static bool Secret(string label)
            => Regex.IsMatch((label ?? "").Trim(), @"^[?？](?:\s*[?？])+$");
    }
}