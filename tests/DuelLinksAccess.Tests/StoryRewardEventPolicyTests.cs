using Xunit;
namespace DuelLinksAccess.Tests;
public class StoryRewardEventPolicyTests
{
    [Theory]
    [InlineData("在12/3 13:00之後開放", true)]
    [InlineData("收集記憶卡(0/60)", true)]
    [InlineData("Available from 12/3 13:00", true)]
    [InlineData("12/11 12:59截止", false)]
    [InlineData("累積獎勵", false)]
    public void KeepsUnlockDatesAndRequirementsWithoutMistakingTheEventEndDate(string text, bool expected)
        => Assert.Equal(expected, StoryRewardEventPolicy.IsUnlockCondition(text));
    [Fact]
    public void CurrencyFallbackIsRestrictedToVerifiedEvent()
    {
        Assert.Equal(549, StoryRewardEventPolicy.KnownCurrencyId("Event.0202.data.top"));
        Assert.Null(StoryRewardEventPolicy.KnownCurrencyId("Event.9999.data.top"));
    }
    [Theory]
    [InlineData("cwork://Event.0198.page.top", "Event.0198.data.top")]
    [InlineData("cwork://Event.0202.page.top", "Event.0202.data.top")]
    [InlineData("cwork://Event.9999.page.top", "Event.9999.data.top")]
    [InlineData("cwork://Event.0202.page.shop", null)]
    [InlineData("cwork://Event.0202.page.top.extra", null)]
    [InlineData(null, null)]
    public void RecognizesOnlyNativeEventTopPages(string source, string expected)
        => Assert.Equal(expected, StoryRewardEventPolicy.DataRoot(source));
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public void RequiresBothRewardAndStoryStructures(bool rewards, bool scene, bool expected)
        => Assert.Equal(expected, StoryRewardEventPolicy.Supports("cwork://Event.0202.page.top", rewards, scene));
    [Fact]
    public void ReusedBannerFilenameDoesNotIdentifyAnotherEvent()
    {
        Assert.Equal("home_information_lukeman_event", HomeInformationPolicy.BannerKey("file://Event/Ev0202/Images/#/GUI_T_Banner"));
        Assert.Null(HomeInformationPolicy.BannerKey("file://Event/Ev9999/Images/#/GUI_T_Banner"));
    }
    [Fact]
    public void SceneAndRewardPathsRemainSeparatedAcrossEventNumbers()
    {
        Assert.True(StoryRewardEventPolicy.IsScene("Event.0202.data.top.specialepisode.tab.1.number"));
        Assert.True(StoryRewardEventPolicy.IsReward("Event.0198.data.top.reward.list.12"));
        Assert.False(StoryRewardEventPolicy.IsReward("Event.0202.data.top.specialepisode.tab.1.number"));
        Assert.False(StoryRewardEventPolicy.IsScene("Event.0202.data.top.reward.list.12"));
    }
}
