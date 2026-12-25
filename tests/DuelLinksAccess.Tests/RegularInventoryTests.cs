using Xunit;

namespace DuelLinksAccess.Tests
{
    public class RegularInventoryTests
    {
        [Theory]
        [InlineData(true, 0, -1, 1, true)]
        [InlineData(true, 0, -1, 2, false)]
        [InlineData(true, 0, 0, 1, false)]
        [InlineData(true, 5546, -1, 1, false)]
        [InlineData(false, 0, -1, 1, false)]
        public void RecognizesOnlyObservedInventoryEntry(bool list, int item, int group, int rarity, bool expected)
            => Assert.Equal(expected, TradeExecutionPolicy.IsRegularInventory(list, item, group, rarity));

        [Theory]
        [InlineData("CardTrader", true, true)]
        [InlineData("CardTrader", false, false)]
        [InlineData("CardTicket", true, true)]
        [InlineData("BoxChip", true, true)]
        [InlineData("BoxChip", false, false)]
        [InlineData("RespectOrb", true, true)]
        public void UsesDisplayedCollectionOnlyForSupportedModes(string mode, bool ready, bool expected)
            => Assert.Equal(expected, TicketBrowseSourcePolicy.UsesDisplayedList(mode, ready));
    }
}
