using Xunit;
namespace DuelLinksAccess.Tests
{
    public class GrStampPolicyTests
    {
        [Fact]
        public void MatchesOnlyTheObservedRewardPage()
        {
            Assert.True(GrStampPolicy.IsPage("HtjsonPage", "cwork://Stamp.result.htjson", "Stamp.result.cwork"));
            Assert.False(GrStampPolicy.IsPage("HtjsonPage", "cwork://Stamp.result.htjson", "Stamp.other.cwork"));
            Assert.False(GrStampPolicy.IsPage("HtjsonPage", "cwork://other.htjson", "Stamp.result.cwork"));
        }
        [Fact]
        public void MatchesTheVisibleBoardEvenWhenScannedOutOfOrder()
        {
            var positions = new (float, float)[] { (320, -273), (375, -245), (318, -162),
                (263, -246), (378, -188), (321, -219), (265, -188) };
            Assert.Equal(new[] { 6, 2, 4, 3, 5, 1, 0 }, GrStampPolicy.Order(positions));
        }
        [Fact]
        public void RefusesAnUnknownLayout()
        {
            Assert.Empty(GrStampPolicy.Order(new (float, float)[7]));
            Assert.Empty(GrStampPolicy.Order(new (float, float)[6]));
            var positions = new (float, float)[] { (320, -273), (375, -245), (318, -162),
                (263, -246), (378, -188), (321, -260), (265, -188) };
            Assert.Empty(GrStampPolicy.Order(positions));
        }
        [Theory]
        [InlineData("×100", "100")]
        [InlineData("x 2", "2")]
        [InlineData("7", null)]
        [InlineData("未領取", null)]
        public void OnlyTreatsMarkedNumbersAsQuantities(string text, string expected)
            => Assert.Equal(expected, GrStampPolicy.Quantity(text));
    }
}
