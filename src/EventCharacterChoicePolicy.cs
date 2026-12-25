using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class EventCharacterChoicePolicy
    {
        // A row identity, not a shared list binding or a neighbouring row.
        internal static bool IsRow(string path) => path != null && Regex.IsMatch(path,
            @"\AEvent\.[0-9]+\.dialog\.CharaSelect\.[0-9]+\.vals\.list\.[0-9]+\.btns\.[0-9]+\z");

        internal static string SectionPath(string path) => IsRow(path)
            ? path.Substring(0, path.LastIndexOf(".btns.", System.StringComparison.Ordinal)) + ".banner"
            : null;
    }
}
