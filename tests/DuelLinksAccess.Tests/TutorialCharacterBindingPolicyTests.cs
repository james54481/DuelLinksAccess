using Xunit;
namespace DuelLinksAccess.Tests
{
    public class TutorialCharacterBindingPolicyTests
    {
        [Theory]
        [InlineData("OnCharaSelect", true, true, true, 1, 1)]
        [InlineData("OnCharaSelect", true, true, true, 2, 2)]
        [InlineData("OnCharaSubmit", true, true, true, 1, null)]
        [InlineData("OnCharaSelect", false, true, true, 1, null)]
        [InlineData("OnCharaSelect", true, false, true, 1, null)]
        [InlineData("OnCharaSelect", true, true, false, 1, null)]
        [InlineData("OnCharaSelect", true, true, true, 0, null)]
        [InlineData("OnCharaSelect", true, true, true, -1, null)]
        public void OnlyAnEnabledNativeCharacterCallbackSuppliesIdentity(string method, bool integer, bool target, bool enabled, int value, int? expected)
            => Assert.Equal(expected, TutorialCharacterBindingPolicy.CharacterId(method, integer, target, enabled, value));
    }
}
