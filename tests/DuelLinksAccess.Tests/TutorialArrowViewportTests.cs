using Xunit;

namespace DuelLinksAccess.Tests
{
    public class TutorialArrowViewportTests
    {
        [Theory]
        [InlineData(320f, -53f, false)]
        [InlineData(-0.1f, 2f, false)]
        [InlineData(800f, 100f, false)]
        [InlineData(200f, 450f, false)]
        [InlineData(799.9f, 449.9f, true)]
        [InlineData(0f, 0f, true)]
        [InlineData(float.NaN, 25f, false)]
        [InlineData(25f, float.PositiveInfinity, false)]
        public void NeverSendPointerInputOutsideGameViewport(float x, float y, bool expected)
            => Assert.Equal(expected, TutorialArrowPolicy.IsWithinViewport(x, y, 800, 450));
    }
}