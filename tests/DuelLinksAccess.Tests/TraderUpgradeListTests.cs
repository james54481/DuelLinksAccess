using Xunit;
namespace DuelLinksAccess.Tests
{
    public class TraderUpgradeListTests
    {
        [Theory]
        [InlineData(true, 1, "trader_regular_inventory")]
        [InlineData(false, 2, "trader_glossy_list")]
        [InlineData(false, 3, "trader_prismatic_list")]
        [InlineData(false, 1, "trader_generic_list")]
        public void UsesActualTraderListPurpose(bool inventory, int rarity, string key)
            => Assert.Equal(key, TradeExecutionPolicy.TraderListLabel(inventory, rarity));

        [Theory]
        [InlineData("TrChgKira2", "trader_glossy_list")]
        [InlineData("TrChgKira3", "trader_prismatic_list")]
        [InlineData("CardTicket", null)]
        public void DoesNotAnnounceUpgradeAsTicketExchange(string mode, string key)
            => Assert.Equal(key, TradeExecutionPolicy.TraderUpgradeLabel(mode));

        [Theory]
        [InlineData(true, true, true, true)]
        [InlineData(false, true, true, false)]
        [InlineData(true, false, true, false)]
        [InlineData(true, true, false, false)]
        public void OnlyActivatesMatchingCenteredList(bool ready, bool list, bool same, bool expected)
            => Assert.Equal(expected, TradeExecutionPolicy.CanOpenTraderList(ready, list, same));
    }
}
