using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomSearchPolicyTests
{
    [Theory]
    [InlineData("Room.SearchPage.data.list.0", "Room.SearchPage.data.list.0")]
    [InlineData("$.Room.SearchPage.data.list.24.info", "Room.SearchPage.data.list.24")]
    [InlineData("Room.SearchPage.data.list", null)]
    [InlineData("Other.Room.SearchPage.data.list.0", null)]
    [InlineData("Room.SearchPage.f_data.category.0.list.1", null)]
    public void EachRoomStaysBoundToItsOwnRow(string path, string expected) =>
        Assert.Equal(expected, DuelRoomSearchPolicy.Row(path));

    [Fact]
    public void FilterRowsAreNotRoomJoinTargets()
    {
        const string path = "Room.SearchPage.f_data.category.2.list.7";
        Assert.Equal(path, DuelRoomSearchPolicy.Filter(path));
        Assert.Null(DuelRoomSearchPolicy.Row(path));
        Assert.Null(DuelRoomSearchPolicy.Filter("Room.SearchPage.data.list.7"));
    }

    [Fact]
    public void RecycledRoomRowsMustNotActivateANewTarget()
    {
        Assert.True(DuelRoomSearchPolicy.SameTarget("native-action-A", "native-action-A"));
        Assert.False(DuelRoomSearchPolicy.SameTarget("native-action-A", "native-action-B"));
        Assert.False(DuelRoomSearchPolicy.SameTarget("", ""));
    }

    [Fact]
    public void MissingMembershipDoesNotInventACount()
    {
        Assert.Equal("房間甲", DuelRoomSearchPolicy.Summary("房間甲", ""));
        Assert.Equal("房間甲，3/5 位成員", DuelRoomSearchPolicy.Summary("房間甲", "3/5 位成員"));
        Assert.Null(DuelRoomSearchPolicy.Summary(null, "3/5 位成員"));
    }

    [Theory]
    [InlineData("您可以輸入觀戰者ID", true)]
    [InlineData("輸入觀戰者 ID", true)]
    [InlineData("Enter spectator ID", true)]
    [InlineData("您可以輸入決鬥室 ID", false)]
    [InlineData("允許觀戰", false)]
    [InlineData("觀戰者，1 人", false)]
    [InlineData(null, false)]
    public void OnlyTheSpectatorIdPromptChangesTheEntryMode(string input, bool spectator)
    {
        Assert.Equal(spectator, DuelRoomSearchPolicy.IsSpectatorId(input));
        Assert.Equal(spectator ? "room_spectator_entry" : "room_search_join",
            DuelRoomSearchPolicy.EntryKey(DuelRoomSearchPolicy.IsSpectatorId(input)));
    }

    [Fact]
    public void SpectatorIdEditorDoesNotUseTheRoomIdLabel()
    {
        Assert.Equal("room_spectator_editor_title", TextEditorPolicy.TitleKey(TextEditPurpose.RoomSpectatorId));
        Assert.Equal("room_spectator_editor_field", TextEditorPolicy.FieldKey(TextEditPurpose.RoomSpectatorId));
        Assert.Equal("room_editor_title", TextEditorPolicy.TitleKey(TextEditPurpose.RoomId));
    }
}
