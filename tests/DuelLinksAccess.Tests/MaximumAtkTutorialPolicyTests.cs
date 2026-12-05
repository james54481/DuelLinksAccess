using Xunit;

namespace DuelLinksAccess.Tests
{
    public sealed class MaximumAtkTutorialPolicyTests
    {
        [Theory]
        [InlineData("天帝龍樹育革龍", "天帝龍樹育革龍", true, true, true)]
        [InlineData("天帝龍樹育革龍", "天帝龍樹育革龍[R]", true, true, false)]
        [InlineData("天帝龍樹育革龍", "天帝龍樹育革龍", false, true, false)]
        [InlineData("天帝龍樹育革龍", "天帝龍樹育革龍", true, false, false)]
        [InlineData("", "", true, true, false)]
        public void InspectionRejectsOtherCardsHiddenViewsAndStaleBindings(
            string expected, string displayed, bool binding, bool visible, bool accepted)
            => Assert.Equal(accepted, MaximumAtkTutorialPolicy.MatchesInspection(expected, displayed, binding, visible));

        [Theory]
        [InlineData("請查看 MAXIMUM ATK 的數值。", 4, true)]
        [InlineData("请查看MAXIMUM ATK的数值", 4, true)]
        [InlineData("Check the MAXIMUM ATK value.", 4, true)]
        [InlineData("請查看 MAXIMUM ATK 的數值", 36, false)]
        [InlineData("使用這隻怪獸攻擊對手吧", 4, false)]
        [InlineData(null, 4, false)]
        public void StepRequiresExactPromptAndLookPosition(string text, int location, bool expected)
            => Assert.Equal(expected, MaximumAtkTutorialPolicy.IsStep(text, location));

        [Theory]
        [InlineData(true, 2, 0, 16, 4000, 0u, true)]
        [InlineData(false, 2, 0, 16, 4000, 0u, false)]
        [InlineData(true, 3, 0, 16, 4000, 0u, false)]
        [InlineData(true, 2, 0, 0, 4000, 0u, false)]
        [InlineData(true, 2, 0, 16, 4000, 8u, false)]
        public void CardRequiresTheLocalNonCommandTarget(bool local, int pos, int index, int uid,
            int atk, uint mask, bool expected)
            => Assert.Equal(expected, MaximumAtkTutorialPolicy.IsCard(local, pos, index, uid, atk, mask));

        [Theory]
        [InlineData("MAXIMUM ATK/4000", 4000, true)]
        [InlineData("MAXIMUM ATK 4000", 4000, true)]
        [InlineData("MAXIMUM ATK/4000", 3000, false)]
        [InlineData("請查看MAXIMUM ATK的數值", 4000, false)]
        [InlineData("ATK/4000", 4000, false)]
        public void OnlyThePopupValueIsAccepted(string text, int atk, bool expected)
            => Assert.Equal(expected, MaximumAtkTutorialPolicy.MatchesLabel(text, atk));
    }
}
