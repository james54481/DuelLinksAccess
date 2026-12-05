using Xunit;

namespace DuelLinksAccess.Tests
{
    public class MaximumEffectPolicyTests
    {
        [Theory]
        [InlineData(4, 1, 1, 2)] // middle continuous effect is unavailable, right is the lesson target
        [InlineData(5, 0, 1, 2)]
        [InlineData(5, 0, -1, 2)]
        [InlineData(5, 2, 1, 0)]
        [InlineData(5, -1, -1, 2)]
        [InlineData(5, -1, 1, 0)]
        [InlineData(0, 1, 1, -1)]
        public void NavigationUsesOnlyAvailableEffects(int mask, int current, int direction, int expected)
            => Assert.Equal(expected, MaximumEffectPolicy.Move(mask, 3, current, direction));

        [Theory]
        [InlineData(2, 2, true, true, false, true, true)]
        [InlineData(2, -1, true, true, false, true, true)]
        [InlineData(1, 1, true, true, false, true, false)]
        [InlineData(2, 0, true, true, false, true, false)]
        [InlineData(2, 2, false, true, false, true, false)]
        [InlineData(2, 2, true, false, false, true, false)]
        [InlineData(2, 2, true, true, true, true, false)]
        [InlineData(2, 2, true, true, false, false, false)]
        public void ConfirmRequiresVerifiedEnabledNativeSelection(int index, int requested, bool announced,
            bool enabled, bool pending, bool callback, bool expected)
            => Assert.Equal(expected, MaximumEffectPolicy.CanConfirm(4, 3, index, requested, announced, enabled, pending, callback));
    }
}