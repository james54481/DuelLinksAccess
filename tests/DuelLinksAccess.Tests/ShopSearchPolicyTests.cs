using Xunit;

namespace DuelLinksAccess.Tests
{
    public class ShopSearchPolicyTests
    {
        [Theory]
        [InlineData("青眼", -1, false, 1)]
        [InlineData("青 眼", 1, true, 3)]
        [InlineData("青眼", 3, true, 1)]
        [InlineData("abc", -1, false, 2)]
        [InlineData("沒有", 2, true, -1)]
        [InlineData(" ", 2, false, -1)]
        public void FindsProductByNameWithoutChangingText(string query, int focus, bool next, int expected)
        {
            string[] names = { null, "青眼白龍", "ＡＢＣ", "青眼套組" };
            Assert.Equal(expected, ShopSearchPolicy.Find(names.Length, focus, next, query, i => names[i]));
        }

        [Theory]
        [InlineData("文字搜尋", true)]
        [InlineData(" Text Search ", true)]
        [InlineData("搜尋", false)]
        [InlineData("文字搜尋：卡盒", false)]
        [InlineData("購買水晶", false)]
        [InlineData(null, false)]
        public void NativeShortcutOnlyTargetsExactSearchControl(string label, bool allowed)
            => Assert.Equal(allowed, ShopSearchPolicy.IsNativeSearch(label));

        [Fact]
        public void NativeNoResultsDoesNotConfusePurchaseOrLoading()
        {
            Assert.True(ShopSearchPolicy.IsNativeEmptyResult("沒有可顯示的商品"));
            Assert.False(ShopSearchPolicy.IsNativeEmptyResult("正在載入商品"));
            Assert.False(ShopSearchPolicy.IsNativeEmptyResult("購買水晶"));
        }

        [Theory]
        [InlineData("1包", "50 寶石", "1包。50 寶石")]
        [InlineData("50", "50 寶石", "50 寶石")]
        [InlineData("3包", "3包", "3包")]
        [InlineData(null, "$4.99", "$4.99")]
        [InlineData("免費領取", null, "免費領取")]
        public void PurchaseSpeechPreservesQuantityAndPrice(string quantity, string price, string expected)
            => Assert.Equal(expected, ShopSearchPolicy.JoinPurchaseLabel(quantity, price));

        [Theory]
        [InlineData(true, "50", "50", "50 水晶")]
        [InlineData(true, null, "250", "250 水晶")]
        [InlineData(true, "", "500", "500 水晶")]
        [InlineData(true, "1,500", "1500", "1,500 水晶")]
        [InlineData(true, "50 水晶", "50", "50 水晶")]
        [InlineData(true, "特價", "NT$150", "NT$150")]
        [InlineData(false, "500", "NT$150", "NT$150")]
        [InlineData(false, null, "500", "500")]
        [InlineData(true, null, null, null)]
        public void CrystalUnitRequiresVisibleNativeCrystalMode(bool visible, string nativeCrystal,
            string otherPrice, string expected)
            => Assert.Equal(expected, ShopSearchPolicy.ResolveSalePrice(visible, nativeCrystal, otherPrice, "水晶"));

        [Theory]
        [InlineData(null, "30包。1500 水晶 (+80 贈品)", "30包。1500 水晶 (+80 贈品)")]
        [InlineData("購買選項，共 6 項。方向鍵瀏覽。", "1包。50 寶石 (限制：1回限定)",
            "購買選項，共 6 項。方向鍵瀏覽。 1包。50 寶石 (限制：1回限定)")]
        public void InstructionsAreOptionalWithoutChangingOptionDetails(string intro, string option, string expected)
            => Assert.Equal(expected, ShopSearchPolicy.PurchaseAnnouncement(intro, option));

        [Fact]
        public void EmptyCategoryDoesNotReadItems()
            => Assert.Equal(-1, ShopSearchPolicy.Find(0, 0, false, "商品", _ => throw new Exception()));
        [Theory]
    [InlineData("道具卡套","道具卡套")]
    [InlineData("載入中",null)]
    [InlineData("未知商品",null)]
    [InlineData("Loading...",null)]
    [InlineData("Button",null)]
    [InlineData("100",null)]
    [InlineData("https://example.com",null)]
    public void ProductTitleMustBeActualVisibleText(string title,string expected)
        => Assert.Equal(expected,ShopSearchPolicy.NativeProductTitle(title,"載入中","未知商品"));

    [Theory]
    [InlineData("100",true,0,false,"100 寶石")]
    [InlineData("100",false,0,false,null)]
    [InlineData("50",false,50,false,"50 水晶")]
    [InlineData("NT$ 125",false,0,false,"NT$ 125")]
    [InlineData("100",true,0,true,"售罄")]
    public void NativePriceUsesOnlyExplicitCurrency(string price,bool gem,int crystals,bool sold,string expected)
        => Assert.Equal(expected,ShopSearchPolicy.NativeBoundPrice(price,gem,crystals,sold,"寶石","水晶","售罄"));

}
}
