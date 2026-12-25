using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class ResultExperienceLabels
    {
        private const string Number = @"(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)";
        private static readonly Regex Gain = new(@"^\(\s*\+\s*(?<base>" + Number
            + @")(?:\s*[×xX]\s*(?<multiplier>[1-9][0-9]*))?\s*\)$");

        private static string GainForSpeech(Match gain)
        {
            string amount = gain.Groups["base"].Value;
            string multiplier = gain.Groups["multiplier"].Value;
            if (multiplier.Length == 0) return amount;
            if (int.TryParse(amount, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out int xp)
                && int.TryParse(multiplier, NumberStyles.None, CultureInfo.InvariantCulture, out int factor))
                return ((long)xp * factor).ToString(CultureInfo.InvariantCulture);
            return amount + " × " + multiplier;
        }

        internal static IEnumerable<string> Apply(IEnumerable<string> source,
            string levelFormat, string progressFormat, string gainedFormat,
            Action<string> defer = null, Action onLevelUpTransition = null, Action<int> onLevelUpLevel = null, Action<string> onExperienceMultiplier = null)
        {
            var values = source.Select(s => s?.Trim()).Where(s => !string.IsNullOrEmpty(s)).ToArray();
            for (int i = 0; i < values.Length; i++)
            {
                bool heading = values[i] == "角色等級" || values[i] == "角色等级"
                    || values[i].Equals("Character Level", StringComparison.OrdinalIgnoreCase);
                // The native level-up animation exposes an additional copy of the
                // new level before the rollover: Level, 11, 11, 2500, (+500).
                // Never send that tuple through generic speech or treat it as
                // final XP, even if a control behind the popup is interactable.
                if (heading && onLevelUpTransition != null && i + 4 < values.Length
                    && Regex.IsMatch(values[i + 1], @"^[0-9]+$")
                    && values[i + 1] == values[i + 2]
                    && Regex.IsMatch(values[i + 3], "^" + Number + "$")
                    && Gain.IsMatch(values[i + 4]))
                {
                    onLevelUpTransition();
                    if (int.TryParse(values[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int level))
                        onLevelUpLevel?.Invoke(level);
                    i += 4;
                    continue;
                }
                if (heading && i + 3 < values.Length && Regex.IsMatch(values[i + 1], @"^[0-9]+$")
                    && Regex.IsMatch(values[i + 2], "^" + Number + "$") )
                {
                    var gained = Gain.Match(values[i + 3]);
                    if (gained.Success)
                    {
                        var fields = new[] {
                            string.Format(CultureInfo.InvariantCulture, levelFormat, values[i + 1]),
                            string.Format(CultureInfo.InvariantCulture, progressFormat, values[i + 2]),
                            string.Format(CultureInfo.InvariantCulture, gainedFormat, GainForSpeech(gained))
                        };
                        if (gained.Groups["multiplier"].Success)
                            onExperienceMultiplier?.Invoke(gained.Groups["multiplier"].Value);
                        if (defer != null) defer(string.Join(". ", fields));
                        else foreach (string field in fields) yield return field;
                        i += 3;
                        continue;
                    }
                }
                // Preserve unfamiliar layouts verbatim; never infer missing XP,
                // add gains again, or confuse reward quantities with experience.
                yield return values[i];
            }
        }
    }
}

namespace DuelLinksAccess
{
    // Read only settled XP. Native controls and non-XP speech are not gated.
    internal sealed class ResultExperienceAnnouncement
    {
        private string _candidate;
        private float _since, _last;
        private int _samples;
        public string Spoken { get; private set; }
        internal static bool IsReadyButton(string label)
        {
            switch (label?.Trim().ToUpperInvariant())
            {
                case "NEXT": case "OK": case "END":
                case "下一個": case "下一步": case "下一個頁面": case "確定": case "結束":
                case "下一个": case "确定": case "结束":
                    return true;
                default: return false;
            }
        }
        public bool Observe(string experience, bool ready, float now)
        {
            if (Spoken != null) return false;
            if (!ready || string.IsNullOrEmpty(experience))
            {
                _candidate = null;
                _samples = 0;
                return false;
            }
            if (_candidate != experience || now < _last || now - _last > 0.7f)
            {
                _candidate = experience;
                _since = _last = now;
                _samples = 1;
                return false;
            }
            _last = now;
            _samples++;
            if (_samples < 3 || now - _since < 0.55f) return false;
            Spoken = experience;
            return true;
        }
        public void Reset()
        {
            _candidate = Spoken = null;
            _since = _last = 0;
            _samples = 0;
        }
    }
}
