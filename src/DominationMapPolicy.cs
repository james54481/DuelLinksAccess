using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;

namespace DuelLinksAccess
{
    // james54481, 2026-12-14: identities come from each native map node.
    public static class DominationMapPolicy
    {
        public static bool Page(string name) => name == "DominationTopPage";
        public static bool MapListPage(string name) => name == "RouletteSelect";
        public const string MapListPath = "Event.DuelDomination.data.map_select.target";
        public const string MapListAreaPrefix = MapListPath + ".area.";
        public static int MapListIndex(string areaPath, string loopPath)
        {
            if (areaPath != loopPath || areaPath == null
                || !areaPath.StartsWith(MapListAreaPrefix, StringComparison.Ordinal)) return -1;
            string suffix = areaPath.Substring(MapListAreaPrefix.Length);
            return Regex.IsMatch(suffix, @"^(?:0|[1-9][0-9]{0,2})$") && int.TryParse(suffix, out int id) ? id : -1;
        }
        public static bool LockedMapCard(string sprite) => sprite == "GUI_T_AreaBtnLock";
        public static bool OpenMapCard(string sprite)
            => Regex.IsMatch(sprite ?? "", @"^GUI_T_AreaBtn[0-9]{2}$");
        public static string MapListProgress(string value)
            => Regex.IsMatch(value ?? "", @"^[0-9]+/[0-9]+$") ? value : null;
        public static bool OpensLater(string text)
            => Regex.IsMatch(text ?? "", @"解鎖|解放|尚未開放|鎖定|開放時間|開放日期|開放預定|\blocked\b|\bunlock(?:s|ed)?\b",
                RegexOptions.IgnoreCase)
                && !Regex.IsMatch(text ?? "", @"已解鎖|已解放|已開放|已解除鎖定|^\s*unlocked[.!]?\s*$", RegexOptions.IgnoreCase);
        public static bool MapListNumber(string text)
            => Regex.IsMatch(text ?? "", @"^\s*(?:map|地圖)\s*[1-9][0-9]*\s*$", RegexOptions.IgnoreCase);
        public static int AreaId(string name)
            => name != null && Regex.IsMatch(name, @"^Area[1-9][0-9]*$")
                && int.TryParse(name.Substring(4), out int id) ? id : 0;
        public static bool Matches(string name, string nativeArea)
            => AreaId(name) > 0 && int.TryParse(nativeArea, out int id) && id == AreaId(name);
        public static bool CanSubmitMapArea(string pageName, string areaName,
            string expectedArea, string liveArea, string liveCanMove)
            => Page(pageName) && expectedArea == liveArea
                && Matches(areaName, liveArea) && Flag(liveCanMove) == true;

        public static bool DuelistInArea(string path, string area)
            => DuelistPath(path) != null && !string.IsNullOrEmpty(area)
                && path.StartsWith("Event.DuelDomination.data.top.area." + area + ".duelist.",
                    StringComparison.Ordinal);

        public static bool? Flag(string value) => bool.TryParse(value, out bool flag) ? flag : null;
        public static string DuelistPath(string path)
            => path != null && Regex.IsMatch(path, @"^Event\.DuelDomination\.data\.top\.area\.[1-9][0-9]*\.duelist\.[0-9]+$") ? path : null;
        public static bool DuelistRow(string name)
            => Regex.IsMatch(name ?? "", @"^Duelist(?:0|[1-9][0-9]*)$");

        public static bool DistinctDuelControls(string rowName, string rowPath,
            string infoName, string infoPath, bool isDescendant)
            => DuelistRow(rowName) && infoName == "btn" && isDescendant
                && DuelistPath(rowPath) != null && rowPath == infoPath;

        public static int? ChallengeAp(IEnumerable<string> parts)
        {
            var native = parts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToArray();
            var sources = native.Concat(native.Zip(native.Skip(1), (left, right) => left + " " + right));
            var costs = new HashSet<int>();
            foreach (var text in sources)
            {
                var match = Regex.Match(text, @"^AP\s*[:：]?\s*[-−－]?\s*([0-9]{1,5})$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (match.Success && int.TryParse(match.Groups[1].Value, out int count)) costs.Add(count);
            }
            return costs.Count == 1 ? costs.First() : null;
        }

        public static string ButtonKey(string name) => name switch {
            "BackButton" => "screen_back",
            "HomeButton" => "deck_view_home",
            "HideUIButton" => "domination_hide_ui",
            _ => null
        };
    }
}
