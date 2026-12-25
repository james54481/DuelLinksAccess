using Xunit;
namespace DuelLinksAccess.Tests
{
    public class DuelEngineReadModeTests
    {
        [Fact]
        public void ConfirmedOnlineModeSurvivesLastCardLeavingHand()
        {
            var mode = new DuelEngineReadMode();
            Assert.True(mode.Observe(false, 0, 1));
            Assert.True(mode.Observe(false, 0, 0));
            Assert.True(DuelEngineReadMode.UseVisualFace(0, mode.IsHollow));
        }

        [Fact]
        public void ServerModeCanBeRecognizedWithNoHandCards()
        {
            var mode = new DuelEngineReadMode();
            Assert.True(mode.Observe(true, null, 0));
        }

        [Fact]
        public void ResetDoesNotCarryOnlineModeIntoSoloOrTutorial()
        {
            var mode = new DuelEngineReadMode();
            mode.Observe(true, 0, 0);
            mode.Reset();
            Assert.False(mode.Observe(false, 4, 4));
            Assert.False(mode.Observe(false, 0, 0));
            Assert.False(DuelEngineReadMode.UseVisualFace(0, mode.IsHollow));
        }

        [Fact]
        public void AFailedHandQueryDoesNotProveServerMode()
        {
            var mode = new DuelEngineReadMode();
            Assert.False(mode.Observe(false, null, 4));
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void OwnAttackerMustStillBeVisiblyFaceUp(bool visible, bool canAttack)
        {
            var mode = new DuelEngineReadMode();
            mode.Observe(false, 0, 1);
            mode.Observe(false, 0, 0);
            bool faceUp = DuelEngineReadMode.UseVisualFace(0, mode.IsHollow) && visible;
            Assert.Equal(canAttack, AttackFallbackPolicy.CanOfferAttack(true, faceUp, true, 0x80));
        }

        [Fact]
        public void APositiveEngineFaceDoesNotRequireVisualFallback()
        {
            Assert.False(DuelEngineReadMode.UseVisualFace(1, true));
        }
    }
}
