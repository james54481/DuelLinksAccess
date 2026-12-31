using Xunit;
namespace DuelLinksAccess.Tests
{
    public class StoreGiftPolicyTests
    {
        [Theory]
        [InlineData("Store","btn","專屬贈禮內容","store_monthly_gift_details")]
        [InlineData("Store","spbtn","專屬贈禮內容",null)]
        [InlineData("Store","btn","購買",null)]
        [InlineData("ShopLineup","btn","專屬贈禮內容",null)]
        public void EntrancesAreScoped(string screen,string name,string label,string expected)
            => Assert.Equal(expected, StoreGiftPolicy.EntryKey(screen,name,label));
        [Theory]
        [InlineData("Store","HtjsonDialog","專屬贈禮內容。每月水晶優惠組合。可獲得以下特殊加工道具",StoreGiftKind.Contents)]
        [InlineData("Store","HtjsonDialog","每月水晶優惠組合詳情。購買專屬贈禮的特殊加工道具的應用範例",StoreGiftKind.MonthlyDetails)]
        [InlineData("ShopLineup","HtjsonDialog","專屬贈禮內容。每月水晶優惠組合。可獲得以下特殊加工道具",StoreGiftKind.None)]
        [InlineData("Store","HtjsonDialog","專屬贈禮內容",StoreGiftKind.None)]
        [InlineData("Store","HtjsonDialog","使用條款\n（Yu-Gi-Oh! Duel Links）\n科樂美數碼娛樂株式會社。科樂美條款。平台條款",StoreGiftKind.LegalTerms)]
        [InlineData("Store","HtjsonDialog","虛擬貨幣使用條款\n虛擬貨幣條款。水晶。科樂美條款",StoreGiftKind.CurrencyTerms)]
        [InlineData("Store","HtjsonDialog","國家和地區:Taiwan。法律遵循及隱私。使用條款。遊戲內貨幣使用條款。隱私政策。關閉",StoreGiftKind.None)]
        [InlineData("Store","HtjsonDialog","隱私政策。科樂美條款",StoreGiftKind.None)]
        [InlineData("ShopLineup","HtjsonDialog","虛擬貨幣使用條款\n虛擬貨幣條款。水晶。科樂美條款",StoreGiftKind.None)]
        [InlineData("Store","HtjsonDialog","[App內購買]。水晶的說明。玩家最多可持有99999個付費水晶",StoreGiftKind.ImportantMatters)]
        [InlineData("Store","HtjsonDialog","[App內購買]。僅購買須知",StoreGiftKind.None)]
        [InlineData("ShopLineup","HtjsonDialog","[App內購買]。水晶的說明。玩家最多可持有",StoreGiftKind.None)]
        public void OnlyVerifiedDialogsMatch(string screen,string dialog,string body,StoreGiftKind expected)
            => Assert.Equal(expected, StoreGiftPolicy.Identify(screen,dialog,body));
        [Theory]
        [InlineData("Store", "HtjsonDialog", "您將購買以下道具：。【僅限1次】超值的水晶優惠組合。NT$ 125。[商品詳情]。商品主體・付費水晶：250・免費水晶：100。確認購買。取消。購買", true)]
        [InlineData("Store", "HtjsonDialog", "您將購買以下道具：。水晶。商品詳情。商品主體。付費水晶：5000。確認購買。取消。購買", true)]
        [InlineData("Store", "HtjsonDialog", "您將購買以下道具：。卡牌。商品詳情。商品主體。水晶：500。確認購買。取消。購買", false)]
        [InlineData("Store", "HtjsonDialog", "[App內購買]。水晶的說明。玩家最多可持有99999個付費水晶", false)]
        [InlineData("ShopLineup", "HtjsonDialog", "您將購買以下道具。商品詳情。商品主體。付費水晶。確認購買。取消", false)]
        [InlineData("Store", "ConfirmDialog", "您將購買以下道具。商品詳情。商品主體。付費水晶。確認購買。取消", false)]
        [InlineData("Store", "HtjsonDialog", null, false)]
        public void CrystalPaymentWarningOnlyMatchesObservedConfirmation(string screen, string dialog, string body, bool expected)
            => Assert.Equal(expected, StoreGiftPolicy.IsCrystalPurchaseConfirmation(screen, dialog, body));

        [Fact]
        public void ReadQuantityOnlyWhenBoundWithinSameRow()
        {
            Assert.True(StoreGiftPolicy.TryQuantityRow(new[]{"明輝加工","1"},out var name,out var qty));
            Assert.Equal("明輝加工",name); Assert.Equal("1",qty);
            Assert.False(StoreGiftPolicy.TryQuantityRow(new[]{"明輝加工","暗色加工","1"},out _,out _));
            Assert.False(StoreGiftPolicy.TryQuantityRow(new[]{"明輝加工"},out _,out _));
        }
        [Fact]
        public void LegalLongLineKeepsAllCharacters()
        {
            string text = new string('甲',90) + "。" + new string('乙',100) + "；" + new string('丙',190);
            var lines = StoreGiftPolicy.LegalLines(text).ToArray();
            Assert.True(lines.Length > 1);
            Assert.All(lines, line => Assert.True(line.Length <= 150));
            Assert.Equal(text, string.Concat(lines));
            Assert.Equal(new[]{"第一條","第二條"},StoreGiftPolicy.LegalLines("第一條\r\n\r\n第二條").ToArray());
        }
    }
}