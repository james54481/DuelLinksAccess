using DuelLinksAccess;
using Xunit;
public class EventShopReadyTests
{
    [Theory]
    [InlineData("AP回復藥水", "AP回復藥水")]
    [InlineData(" AP 回復藥水（小） ", "AP 回復藥水（小）")]
    [InlineData("AP Recovery Potion", "AP Recovery Potion")]
    [InlineData("AP Recovery Potion (Small)", "AP Recovery Potion (Small)")]
    [InlineData("目前無可用的AP回復藥水。", null)]
    [InlineData("載入中", null)]
    [InlineData("50", null)]
    [InlineData("重要事項", null)]
    [InlineData("經驗值藥水", null)]
    public void OnlyNativePotionTitlesAreAccepted(string displayed, string expected)
        => Assert.Equal(expected, ShopSearchPolicy.NativeEventPotionName(displayed));

    [Theory]
    [InlineData("50", "50", "50 水晶")]
    [InlineData("□ ６０", "回復 50 AP", "60 水晶")]
    [InlineData("50", "100", null)]
    [InlineData("0", "回復 50 AP", null)]
    [InlineData("50/100", "2026/12/22", null)]
    public void ReadsOnlyUnambiguousAmountInsideNativePurchaseButton(string a, string b, string expected)
        => Assert.Equal(expected, ShopSearchPolicy.EventPurchaseButtonAmount(new[] { a, b }, "水晶"));

    [Fact]
    public void EventCategoryIsLocalized()
        => Assert.Equal("事件", LocalizationCatalog.Load("zh-TW").Get("shop_category_event"));

    [Theory]
    [InlineData("AP回復藥水", null, "50", "50 水晶")]
    [InlineData("AP回復藥水", null, "５０", "50 水晶")]
    [InlineData("AP回復藥水", "60", "50", "60 水晶")]
    [InlineData("AP回復藥水", "50 水晶", "50", "50 水晶")]
    [InlineData("AP回復藥水", "80 寶石", "50", "80 寶石")]
    [InlineData("AP回復藥水", "已售完", "50", "已售完")]
    [InlineData("AP回復藥水", null, "恢復 50 點 AP", "以水晶計價，金額無法讀取")]
    [InlineData("AP回復藥水", null, "50/100", "以水晶計價，金額無法讀取")]
    [InlineData("AP回復藥水（小）", null, "50", null)]
    [InlineData("經驗值藥水", null, "50", null)]
    public void DoesNotGuessMissingAmountOrOverrideExplicitCurrency(
        string name, string nativePrice, string part, string expected)
        => Assert.Equal(expected, ShopSearchPolicy.NativeEventPotionPrice(
            name, nativePrice, new[] {part}, "水晶", "以水晶計價，金額無法讀取"));
}
