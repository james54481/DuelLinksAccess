using System;
using System.Text.RegularExpressions;
namespace DuelLinksAccess
{
    public static class AnniversaryLotteryPolicy
    {
        public const string Page = "Event.CpLottery.data.top";
        public const string Missions = "Event.CpLottery.data.mission_list";
        public const string Rewards = "Event.CpLottery.data.reward_list";
        public static bool IsMissionRow(string value) => value != null
            && Regex.IsMatch(value, @"^Event\.CpLottery\.data\.mission_list\.body\.list\.[0-9]+$");
        public static bool IsMissionDialog(string root, string body, bool hasRow) =>
            root == "HtjsonDialog" && hasRow && body != null && body.Contains("任務清單")
            && body.Contains("完成任務時自動發送獎勵");
        public static bool IsRewardDialog(string root, string body, bool hasBinding) =>
            root == "HtjsonDialog" && hasBinding && body != null && body.Contains("福引抽獎獎勵")
            && body.Contains("出現機率") && body.Contains("獎勵清單");
        public static bool IsProbability(string value) => value != null
            && Regex.IsMatch(value.Trim(), @"^[0-9]+(?:\.[0-9]+)?[％%]$");
        // Quantities come only from visible text in the same native mission row.
        // The raw ClientWork numeric getter and generic icon labels are unreliable.
        public static string UniqueQuantity(System.Collections.Generic.IEnumerable<string> values)
        {
            var unique = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var value in values)
                if (value != null && Regex.IsMatch(value.Trim(), @"^[0-9]+$")) unique.Add(value.Trim());
            if (unique.Count != 1) return null;
            foreach (string value in unique) return value;
            return null;
        }
        public static int? RewardIndex(string page, string node, string row)
        {
            if (page != Page || node != "img" || row == null) return null;
            var match = Regex.Match(row, @"^Event\.CpLottery\.data\.top\.reward\.data\.([0-9]+)$");
            return match.Success && int.TryParse(match.Groups[1].Value, out int i) ? i : null;
        }
        public static bool IsBackLabel(bool matchingLotteryPage, string label)
            => matchingLotteryPage && string.Equals(label, "Back", StringComparison.Ordinal);
        public static string NativeReward(string text)
            => string.IsNullOrWhiteSpace(text) || text.Trim() is "Button" or "UNKNOWN" ? null : text.Trim();
    }
}
