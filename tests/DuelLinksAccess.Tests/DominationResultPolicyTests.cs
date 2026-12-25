using Xunit;
namespace DuelLinksAccess.Tests
{
    public class DominationResultPolicyTests
    {
        [Theory]
        [InlineData("DominationTopPage", 0.5f, true)]
        [InlineData("DominationTopPage", 4.1f, false)]
        [InlineData("Single", 0.5f, false)]
        [InlineData("boxOpenEffect", 0.5f, false)]
        public void OnlyRecentResultLeadingToTheActivityMap(string page, float time, bool expected)
            => Assert.Equal(expected, DominationResultPolicy.AfterResult(page, time));

        [Theory]
        [InlineData("boxOpenEffect", 0.5f, true)]
        [InlineData("boxOpenEffect", 10f, false)]
        [InlineData("Shop2", 0.5f, false)]
        public void RewardNeedsRecentCapture(string page, float time, bool expected)
            => Assert.Equal(expected, DominationResultPolicy.AfterCapture(page, time));

        [Theory]
        [InlineData(true, false, true, true, true)]
        [InlineData(true, true, true, true, false)]
        [InlineData(false, false, true, true, false)]
        [InlineData(true, false, false, true, false)]
        [InlineData(true, false, true, false, false)]
        public void CaptureRequiresForegroundNativeCover(bool map, bool dialog, bool cover, bool hit, bool expected)
            => Assert.Equal(expected, DominationResultPolicy.Capturable(map, dialog, cover, hit));

        [Theory]
        [InlineData("下一個", true)]
        [InlineData("NEXT", true)]
        [InlineData("購買", false)]
        public void UsesExactNextLabel(string text, bool expected)
            => Assert.Equal(expected, DominationResultPolicy.IsNext(text));
    }
}
