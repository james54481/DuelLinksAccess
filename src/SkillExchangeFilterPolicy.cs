namespace DuelLinksAccess
{
    internal static class SkillExchangeFilterPolicy
    {
        internal const string Screen = "SkillTicketList";
        internal static bool IsFilter(string screen, string control) =>
            screen == Screen && (control == "Speed" || control == "Rush" || control == "Exchangeable");

        internal static bool HideControl(string screen, string control, bool isScrollbarOrChild) =>
            screen == Screen && (control == "Scrollbar" || isScrollbarOrChild);

        internal static string SelectionKey(bool? isOn) => isOn switch
        {
            true => "friend_tab_selected",
            false => "deck_auto_not_selected",
            _ => null
        };
    }
}