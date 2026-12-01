using System.Text.RegularExpressions;
namespace DuelLinksAccess
{
    public static class StoryRewardEventPolicy
    {
        public static string DataRoot(string source)
        {
            var match = Regex.Match(source ?? "", @"^cwork://Event\.(\d{4})\.page\.top$");
            return match.Success ? "Event." + match.Groups[1].Value + ".data.top" : null;
        }
        public static bool IsScene(string path) => Regex.IsMatch(path ?? "",
            @"^Event\.\d{4}\.data\.top\.specialepisode\.tab\.\d+\.number$");
        public static bool IsReward(string path) => Regex.IsMatch(path ?? "",
            @"^Event\.\d{4}\.data\.top\.reward\.list\.\d+$");
        public static bool Supports(string source, bool rewards, bool scene) => DataRoot(source) != null && rewards && scene;
        // Verified from this event's native reward data, not from its artwork.
        public static int? KnownCurrencyId(string dataRoot) => dataRoot == "Event.0202.data.top" ? 549 : null;
        public static bool IsUnlockCondition(string text) => !string.IsNullOrWhiteSpace(text)
            && (text.Contains("收集") || text.Contains("之後開放")
                || text.Contains("Collect", System.StringComparison.OrdinalIgnoreCase)
                || text.Contains("available from", System.StringComparison.OrdinalIgnoreCase));
    }
}
