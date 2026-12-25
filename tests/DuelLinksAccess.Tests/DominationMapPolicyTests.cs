using Xunit;
namespace DuelLinksAccess.Tests;
public class DominationMapPolicyTests
{
    [Theory]
    [InlineData("Area1001", "1001", true)]
    [InlineData("Area1001", "1027", false)]
    [InlineData("Area1001", "", false)]
    [InlineData("Area1001_copy", "1001", false)]
    [InlineData("MapButton", "1001", false)]
    public void RejectsSharedLoopPathOrOtherArea(string name, string id, bool expected)
        => Assert.Equal(expected, DominationMapPolicy.Matches(name, id));
    [Theory]
    [InlineData("True", true)]
    [InlineData("False", false)]
    [InlineData("0", null)]
    [InlineData(null, null)]
    public void MissingMoveStateIsNotAssumedAvailable(string value, bool? expected)
        => Assert.Equal(expected, DominationMapPolicy.Flag(value));
    [Theory]
    [InlineData("Event.DuelDomination.data.top.area.1002.duelist.0", true)]
    [InlineData("Event.DuelDomination.data.top.area.1002", false)]
    [InlineData("Event.DuelDomination.data.top.area.1002.duelist.0.link", false)]
    [InlineData("Room.Main.member.data.list.0", false)]
    public void UsesOnlyExactDuelistRows(string path, bool expected)
        => Assert.Equal(expected, DominationMapPolicy.DuelistPath(path) != null);
    [Theory]
    [InlineData("Duelist0", "btn", true, true, true)]
    [InlineData("Duelist4", "btn", true, false, false)]
    [InlineData("Duelist0", "btn", false, true, false)]
    [InlineData("Area1017", "btn", true, true, false)]
    [InlineData("Duelist0", "CardButton", true, true, false)]
    public void SplitsOnlyNativeDuelistRowAndItsOwnNestedInfo(string row, string info,
        bool nested, bool same, bool expected)
    {
        const string path = "Event.DuelDomination.data.top.area.1017.duelist.0";
        Assert.Equal(expected, DominationMapPolicy.DistinctDuelControls(row, path, info,
            same ? path : "Event.DuelDomination.data.top.area.1009.duelist.0", nested));
    }
    [Theory]
    [InlineData("AP-30", "龍可", 30)]
    [InlineData("AP", "−30", 30)]
    [InlineData("AP 0", null, 0)]
    [InlineData("AP 61/100", null, null)]
    [InlineData("-30", "龍可", null)]
    [InlineData("AP-30", "AP-40", null)]
    public void ReadsOnlyUnambiguousNativeApCost(string first, string second, int? expected)
        => Assert.Equal(expected, DominationMapPolicy.ChallengeAp(new[] { first, second }));

    [Theory]
    [InlineData("DominationTopPage", "Area1017", "1017", "1017", "True", true)]
    [InlineData("DominationTopPage", "Area1017", "1017", "1017", "False", false)]
    [InlineData("DominationTopPage", "Area1017", "1017", "1017", "", false)]
    [InlineData("DominationTopPage", "Area1017", "1018", "1017", "True", false)]
    [InlineData("DominationTopPage", "Area1017", "1018", "1018", "True", false)]
    [InlineData("DominationTopPage", "Duelist0", "1017", "1017", "True", false)]
    [InlineData("RouletteSelect", "Area1017", "1017", "1017", "True", false)]
    public void KeyboardFallbackSubmitsOnlyTheMovableNativeMapArea(
        string page, string node, string expectedArea, string liveArea, string canMove, bool expected)
        => Assert.Equal(expected, DominationMapPolicy.CanSubmitMapArea(page, node, expectedArea, liveArea, canMove));

    [Theory]
    [InlineData("Event.DuelDomination.data.top.area.1021.duelist.1", "1021", true)]
    [InlineData("Event.DuelDomination.data.top.area.1021.duelist.1", "102", false)]
    [InlineData("Event.DuelDomination.data.top.area.1011.duelist.0", "1021", false)]
    [InlineData("Event.DuelDomination.data.top.area.1021.duelist.1.link", "1021", false)]
    public void FocusFollowsOnlyTheSelectedAreasDuelists(string path, string area, bool expected)
        => Assert.Equal(expected, DominationMapPolicy.DuelistInArea(path, area));

    [Fact]
    public void ScopeAndNavigationDoNotChangeOtherScreens()
    {
        Assert.True(DominationMapPolicy.Page("DominationTopPage"));
        Assert.False(DominationMapPolicy.Page("HtjsonPage"));
        Assert.Equal("screen_back", DominationMapPolicy.ButtonKey("BackButton"));
        Assert.Equal("domination_hide_ui", DominationMapPolicy.ButtonKey("HideUIButton"));
        Assert.Null(DominationMapPolicy.ButtonKey("GachaButton"));
    }
}
