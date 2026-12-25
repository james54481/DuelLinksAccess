using Xunit;
namespace DuelLinksAccess.Tests;
public class BoxChipBalanceTests
{
    [Theory]
    [InlineData("100", "/667", 100, 667)]
    [InlineData("100／", " 667 ", 100, 667)]
    [InlineData("100", "／0", 100, 0)]
    [InlineData("100", "/1,234", 100, 1234)]
    public void ReadsNativeCostAndHoldings(string use, string own, int cost, long balance)
    {
        Assert.True(TradeExecutionPolicy.TryReadBoxChipCostLine(use, own, out var actualCost, out var actualBalance));
        Assert.Equal(cost, actualCost);
        Assert.Equal(balance, actualBalance);
    }

    [Theory]
    [InlineData("100", "")]
    [InlineData("0", "667")]
    [InlineData("100", "6,67")]
    [InlineData("100", "-1")]
    [InlineData("100/667", "")]
    [InlineData(null, "667")]
    public void NeverTurnsIncompleteOrUnrelatedTextIntoABalance(string use, string own)
        => Assert.False(TradeExecutionPolicy.TryReadBoxChipCostLine(use, own, out _, out _));
}
