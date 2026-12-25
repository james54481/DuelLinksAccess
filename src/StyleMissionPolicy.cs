using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class StyleMissionPolicy
    {
        internal static bool IsEntrance(string screen, string name, string label,
            bool contentChild, bool hasDuel, bool hasAutoDuel, bool hasDeck, int candidates)
            => screen == "ScenarioUIDuelAuto" && name == "YgomButton"
                && label == "Button" && contentChild && hasDuel && hasAutoDuel
                && hasDeck && candidates == 1;

        internal static bool IsRowPath(string path)
            => Regex.IsMatch(path ?? "", @"^Single\.Mission\.AnotherMissionDialog\.cwork\.list\.[0-9]+\.mlist\.[0-9]+$");

        internal static string Format(string mission, string progress)
        {
            if (string.IsNullOrWhiteSpace(mission)) return null;
            mission = mission.Trim().TrimEnd('。', '.');
            var match = Regex.Match(progress ?? "", @"^\s*\(?\s*([0-9]+)\s*/\s*([0-9]+)\s*\)?\s*$");
            return match.Success
                ? Loc.Get("style_mission_progress", mission, match.Groups[1].Value, match.Groups[2].Value)
                : mission;
        }
    }
}
