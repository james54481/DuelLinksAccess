using System;
using System.Collections.Generic;
namespace DuelLinksAccess
{
    // james54481, 2026-10-26. Result pages must retain numeric values.
    public static class ResultPagePolicy
    {
        public static bool IsAdvance(string value)
        {
            switch (value?.Trim().ToUpperInvariant())
            {
                case "NEXT": case "OK": case "END": case "WATCH AGAIN": case "RATE":
                case "下一個": case "下一步": case "下一個頁面": case "確定": case "結束":
                case "下一个": case "确定": case "结束": return true;
                default: return false;
            }
        }
        public static string JoinSpeech(string experience, string body, string action, string count)
        {
            var parts = new List<string>();
            foreach (string part in new[] { experience, body, action, count })
                if (!string.IsNullOrWhiteSpace(part)) parts.Add(part.Trim().TrimEnd('.'));
            return string.Join(". ", parts);
        }

        private static readonly System.Text.RegularExpressions.Regex RewardMultiplier =
            new(@"^(?:獎勵倍數|奖励倍数|Reward Multiplier)\s*[:：]?\s*[x×]\s*([1-9][0-9]*)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        public static (string Body, string Experience, bool BareBanner) ComposeNative(
            IEnumerable<string> parts, string experience, string xpFactor, string rewardFormat, string xpFormat)
        {
            var all = new List<string>(parts);
            var nonBanner = new List<string>();
            string factor = null;
            foreach (var part in all)
            {
                var match = RewardMultiplier.Match(part?.Trim() ?? "");
                if (match.Success) factor ??= match.Groups[1].Value;
                else nonBanner.Add(part);
            }
            if (!string.IsNullOrEmpty(experience))
            {
                string multiplier = factor != null ? string.Format(rewardFormat, factor)
                    : !string.IsNullOrEmpty(xpFactor) ? string.Format(xpFormat, xpFactor) : null;
                return (Compose(nonBanner), JoinSpeech(multiplier, experience, null, null), false);
            }
            // The shared banner can persist by itself between result panels.
            // Don't start a second utterance; leave full score/reward pages unchanged.
            if (factor != null && string.IsNullOrEmpty(Compose(nonBanner))) return ("", "", true);
            return (Compose(all), "", false);
        }

        public static string Compose(IEnumerable<string> values)
        {
            var parts = new List<string>();
            bool futureRewards = false;
            foreach (var value in values)
            {
                string text = value?.Trim();
                if (string.IsNullOrEmpty(text)) continue;
                if (IsAdvance(text)) { futureRewards = false; continue; }
                if (text == "角色升級獎勵" || text == "角色升级奖励"
                    || text == "Character Level-Up Rewards") { futureRewards = true; continue; }
                if (!futureRewards) parts.Add(text);
            }
            return string.Join(". ", parts);
        }
    }
    public sealed class ResultLevelUpRewardSpeech
    {
        private bool _announced;
        private float? _entered;
        public string Observe(bool visible, float now, string reward, string hint)
        {
            if (!visible) { Reset(); return null; }
            if (_announced) return null;
            _entered ??= now;
            if (string.IsNullOrWhiteSpace(reward) && now - _entered.Value < 1.25f)
                return null;
            _announced = true;
            return ResultPagePolicy.JoinSpeech(null, reward, hint, null);
        }
        public void Reset() { _entered = null; _announced = false; }

        public static bool MatchesGrantedLevel(string path, int boundLevel, int reachedLevel)
        {
            if (reachedLevel <= 0 || boundLevel != reachedLevel || path == null) return false;
            var fields = path.Split('.');
            return fields.Length == 4 && fields[0] == "Chara" && fields[2] == "itemDic"
                && int.TryParse(fields[1], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int character) && character > 0
                && fields[3] == reachedLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static int? UniqueQuantity(IEnumerable<string> labels)
        {
            int? quantity = null;
            foreach (string label in labels)
            {
                string value = label?.Trim().TrimStart('×', 'x', 'X').Trim();
                if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int n) || n <= 0) continue;
                if (quantity.HasValue && quantity != n) return null;
                quantity = n;
            }
            return quantity;
        }
    }

    public sealed class ResultLevelUpHint
    {
        private bool _visible;
        public bool Observe(bool visible)
        {
            bool announce = visible && !_visible;
            _visible = visible;
            return announce;
        }
        public void Reset() { _visible = false; }
    }

    public sealed class ResultPageAnnouncement
    {
        private string _pending, _spoken;
        private float _since;
        public bool Observe(string text, float now)
        {
            if (text != _pending) { _pending = text; _since = now; return false; }
            if (string.IsNullOrEmpty(text) || text == _spoken || now - _since < 0.8f) return false;
            _spoken = text;
            return true;
        }
        public void Reset() { _pending = _spoken = null; _since = 0; }
    }
}
