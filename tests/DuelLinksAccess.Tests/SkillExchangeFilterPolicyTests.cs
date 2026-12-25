using Xunit;
namespace DuelLinksAccess.Tests
{
    public class SkillExchangeFilterPolicyTests
    {
        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public void IndependentFiltersReportTheirOwnToggle(bool speed, bool rush)
        {
            Assert.Equal(speed ? "friend_tab_selected" : "deck_auto_not_selected",
                SkillExchangeFilterPolicy.SelectionKey(speed));
            Assert.Equal(rush ? "friend_tab_selected" : "deck_auto_not_selected",
                SkillExchangeFilterPolicy.SelectionKey(rush));
        }

        [Fact]
        public void UnknownControlStateDoesNotClaimUnselected() =>
            Assert.Null(SkillExchangeFilterPolicy.SelectionKey(null));

        [Theory]
        [InlineData("SkillTicketList", "Speed", true)]
        [InlineData("SkillTicketList", "Rush", true)]
        [InlineData("SkillTicketList", "Exchangeable", true)]
        [InlineData("SkillTicketList", "Clear", false)]
        [InlineData("OtherScreen", "Speed", false)]
        public void OnlyThisScreensThreeSwitchesHaveBinarySelection(string screen, string control, bool expected) =>
            Assert.Equal(expected, SkillExchangeFilterPolicy.IsFilter(screen, control));

        [Theory]
        [InlineData("SkillTicketList", "Scrollbar", false, true)]
        [InlineData("SkillTicketList", "Handle", true, true)]
        [InlineData("SkillTicketList", "Rush", false, false)]
        [InlineData("SkillTicketList", "SkillTicketListItemSmall(Clone)", false, false)]
        [InlineData("OtherScreen", "Scrollbar", true, false)]
        public void RemovesOnlyScrollChromeOnThisScreen(string screen, string control, bool scroll, bool expected) =>
            Assert.Equal(expected, SkillExchangeFilterPolicy.HideControl(screen, control, scroll));
    }
}