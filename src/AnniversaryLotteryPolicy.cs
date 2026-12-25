using System;
using System.Text.RegularExpressions;
namespace DuelLinksAccess
{
    public static class AnniversaryLotteryPolicy
    {
        public const string Page = "Event.CpLottery.data.top";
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
