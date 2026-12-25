using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class ShopEntrancePolicyTests
{
    [Theory]
    [InlineData("Layer4/SingleFooter/AreaButtons/Shop/YgomButton", true, true)]
    [InlineData("Layer4/SingleFooter/AreaButtons/Shop/YgomButton", false, false)]
    [InlineData("Layer4/SingleFooter/AreaButtons/CardTrader/YgomButton", true, false)]
    [InlineData("Layer4/OtherFooter/AreaButtons/Shop/YgomButton", true, false)]
    [InlineData("Shop", true, false)]
    [InlineData(null, true, false)]
    public void OnlyProvenFooterReplacesBuilding(string path, bool clearOfTutorial, bool expected)
        => Assert.Equal(expected, ShopEntrancePolicy.HideBuilding(path, clearOfTutorial));

    [Fact]
    public void TraditionalChineseDistinguishesShopFromTrader()
    {
        var text = LocalizationCatalog.ReadCatalog("zh-TW");
        Assert.Equal("商店", text["home_shop"]);
        Assert.Equal("卡片交易商", text["map_card_trader"]);
        Assert.Equal("卡片交易商", text["trader_entered"]);
        Assert.Equal("卡片交易商：共 32 項", string.Format(text["trader_items"], 32));
        Assert.Equal("卡片交易商 EX", text["shortcut_traderEx"]);
    }
}