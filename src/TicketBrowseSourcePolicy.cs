namespace DuelLinksAccess
{
    public enum TicketBrowseSource { None, Choice, Exchange }
    internal static class TicketBrowseSourcePolicy
    {
        internal static bool IsCurrencyCardExchange(string mode)
            => mode is "BoxChip" or "RespectOrb";

        internal static bool SupportsCardListOperations(string mode, bool isCardTab)
            => mode is "CardTicket" or "CardTrader" or "BoxChip"
                || (mode == "RespectOrb" && isCardTab);

        internal static bool UsesDisplayedList(string mode, bool ready, bool isCardTab = true)
            => ready && SupportsCardListOperations(mode, isCardTab);

        internal static TicketBrowseSource Choose(string mode, int choices, int exchanges)
        {
            // BoxChip.exchangeList is the pending selection, not the catalogue.
            // Never fall back to it while the catalogue is being refreshed.
            if (mode == "BoxChip") return choices > 0 ? TicketBrowseSource.Choice : TicketBrowseSource.None;
            if (exchanges > 0) return TicketBrowseSource.Exchange;
            return choices > 0 ? TicketBrowseSource.Choice : TicketBrowseSource.None;
        }
    }
}
