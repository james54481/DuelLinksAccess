using Xunit;

namespace DuelLinksAccess.Tests
{
    public class TutorialUiPointerPolicyTests
    {
        [Theory]
        [InlineData(true, true, false, false, true, true)]
        [InlineData(false, true, false, false, true, false)]
        [InlineData(true, false, false, false, true, false)]
        [InlineData(true, true, true, false, true, false)]
        [InlineData(true, true, false, true, true, false)]
        [InlineData(true, true, false, false, false, false)]
        public void RecoveryRequiresAnActiveDuelTutorialUiTarget(bool tutorial, bool enabled, bool swipe, bool world, bool ui, bool expected)
            => Assert.Equal(expected, TutorialArrowPolicy.CanRecoverDuelUi(tutorial, enabled, swipe, world, ui));

        [Theory]
        [InlineData(true, true, true, true)]
        [InlineData(true, false, true, false)]
        [InlineData(true, true, false, false)]
        [InlineData(false, true, true, false)]
        public void RecoveryNeverDispatchesToAnUnverifiedRaycast(bool registered, bool target, bool accepted, bool expected)
            => Assert.Equal(expected, TutorialArrowPolicy.ShouldSendRecoveredUi(registered, target, accepted));
    }
}