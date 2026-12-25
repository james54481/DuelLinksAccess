using Xunit;
namespace DuelLinksAccess.Tests
{
    public class PickGiftPolicyTests
    {
        [Fact]
        public void TomorrowIsNotAnActionableClaim()
        {
            const string tomorrow = "明日禮物（第2天）";
            Assert.Equal(2, PickGiftPolicy.PreviewDay(tomorrow));
            Assert.Equal(0, PickGiftPolicy.Today(new[] {tomorrow}));
            Assert.Equal(0, PickGiftPolicy.PreviewDay("今日禮物(第2天)"));
            Assert.True(PickGiftPolicy.NextLabel("下一個"));
            Assert.False(PickGiftPolicy.NextLabel("明日獎勵下一個"));
            Assert.True(PickGiftPolicy.ObservedPreview("cwork://Logbo.Select.page4064", 2, new[] {"12/27/2026\u00a022:59截止"}));
            Assert.False(PickGiftPolicy.ObservedPreview("cwork://Other.Select.page4064", 2, new[] {"12/27/2026\u00a022:59截止"}));
        }

        [Fact]
        public void CampaignScopeAndTodayAreExplicit()
        {
            Assert.True(PickGiftPolicy.Page("cwork://Logbo.Select.page4064"));
            Assert.False(PickGiftPolicy.Page("cwork://Other.Select.page4064"));
            Assert.Equal(1, PickGiftPolicy.Today(new[] { "今日禮物(第1天)", "第2天" }));
            Assert.Equal(0, PickGiftPolicy.Today(new[] { "第2天" }));
        }

        [Fact]
        public void OnlyHighestRowIsActionableAndUsesLeftToRightOrder()
        {
            var positions = new[] { (300f, 260f), (200f, 310f), (400f, 305f), (300f, 309f), (400f, 260f) };
            Assert.Equal(new[] {1, 3, 2}, PickGiftPolicy.ActiveRow(positions, 15f));
        }

        [Fact]
        public void ObservedEditionDoesNotLeakIntoTheNextDayOrEdition()
        {
            string[] labels = { "12/27/2026\u00a022:59截止" };
            Assert.Equal(("pick_gift_skill_chips", "10"), PickGiftPolicy.ObservedDayOne("cwork://Logbo.Select.page4064", 1, 1, 3, labels));
            Assert.Null(PickGiftPolicy.ObservedDayOne("cwork://Logbo.Select.page4064", 2, 1, 3, labels).NameKey);
            Assert.Null(PickGiftPolicy.ObservedDayOne("cwork://Logbo.Select.page4065", 1, 1, 3, labels).NameKey);
            Assert.Null(PickGiftPolicy.ObservedDayOne("cwork://Logbo.Select.page4064", 1, 1, 3, new[] {"12/27/2027 22:59截止"}).NameKey);
        }

        [Theory]
        [InlineData("×2,000","2,000")]
        [InlineData("擁有數量：974",null)]
        [InlineData("第2天",null)]
        public void CountIsNotAPlayerBalanceOrDay(string label, string expected) => Assert.Equal(expected, PickGiftPolicy.Count(label));
    }
}
