using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomLabelPolicyTests
{
    [Theory]
    [InlineData("Room.CreatePage.data.category.reg.list.people", "CreatePage")]
    [InlineData("$.Room.SearchPage.data.list.0", "SearchPage")]
    [InlineData("Room.CreatePage.data", "CreatePage")]
    [InlineData("Other.Room.CreatePage.data", null)]
    [InlineData("Room.CreatePage.database", null)]
    [InlineData("Shop.Lineup.data", null)]
    public void ScopeRequiresAnActualObservedRoomPage(string path, string expected) =>
        Assert.Equal(expected, DuelRoomLabelPolicy.Page(path));

    [Theory]
    [InlineData("Room.CreatePage.data.category.reg.list.wait.btn", "Room.CreatePage.data.category.reg.list.wait")]
    [InlineData("$.Room.CreatePage.data.category.room.list.entry_rule", "Room.CreatePage.data.category.room.list.entry_rule")]
    [InlineData("Room.CreatePage.data.category.reg", null)]
    [InlineData("Room.SearchPage.data.list.0", null)]
    public void BindingCannotBorrowTheWholeCategoryOrAnotherRoomsRow(string path, string expected) =>
        Assert.Equal(expected, DuelRoomLabelPolicy.Field(path));

    [Fact]
    public void AGroupOfSettingsDoesNotBecomeOneSwitchLabel()
    {
        Assert.Null(DuelRoomLabelPolicy.UniqueSwitchTitle(new[] { "招募成員", "招募觀戰者", "開" }));
        Assert.Equal("招募成員", DuelRoomLabelPolicy.UniqueSwitchTitle(new[] { "招募成員", "關", "招募成員" }));
    }

    [Fact]
    public void MissingTitleMustNotBeReportedAsAKnownControl() =>
        Assert.Null(DuelRoomLabelPolicy.Render(null, "210", false, null));

    [Fact]
    public void NativeSettingValuesArePreserved()
    {
        string value = "飛速決鬥";
        Assert.Contains(value, DuelRoomLabelPolicy.Render("規則", value, true, null));
        Assert.Contains("210", DuelRoomLabelPolicy.Render("決鬥計時器", "210", false, null));
    }
}
