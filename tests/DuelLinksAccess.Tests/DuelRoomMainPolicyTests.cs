using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomMainPolicyTests
{
    [Theory]
    [InlineData("Room.MainPage.data", true)]
    [InlineData("Room.Main.free.data.table.24", true)]
    [InlineData("Room.SearchPage.data", false)]
    [InlineData("Other.Room.MainPage.data", false)]
    [InlineData("Room.MainPage.database", false)]
    public void JoinedRoomLabelsStayInTheJoinedRoom(string path, bool expected) =>
        Assert.Equal(expected, DuelRoomMainPolicy.Page(path));

    [Fact]
    public void TableNamesComeFromTheirOwnNativeWidgets()
    {
        string first = DuelRoomMainPolicy.Summary("牌桌1", "玩家甲", "玩家乙");
        string second = DuelRoomMainPolicy.Summary("牌桌2", "玩家丙", "");
        Assert.Contains("牌桌1", first);
        Assert.DoesNotContain("玩家甲", second);
        Assert.Contains("玩家丙", second);
        Assert.Contains(Loc.Get("room_empty_seat"), second);
    }

    [Fact]
    public void UnknownTableNumberIsNotInvented() =>
        Assert.Contains(Loc.Get("room_table_unknown"), DuelRoomMainPolicy.Summary("", "", ""));

    [Theory]
    [InlineData("・・・", true)]
    [InlineData("...", true)]
    [InlineData("嗨。", false)]
    public void EmptyBubbleMarkersAreNotMessages(string text, bool expected) =>
        Assert.Equal(expected, DuelRoomMainPolicy.EmptyComment(text, "・・・"));

    [Fact]
    public void LoadingCannotBeReportedAsASelectedTab()
    {
        Assert.Null(DuelRoomMainPolicy.SelectedTab(false, 3, 3));
        Assert.Null(DuelRoomMainPolicy.SelectedTab(true, 2, 1));
        Assert.True(DuelRoomMainPolicy.SelectedTab(false, 3, 1));
        Assert.False(DuelRoomMainPolicy.SelectedTab(true, 3, 1));
    }

    [Fact]
    public void AChangedNativeActionRequiresFreshBinding()
    {
        Assert.True(DuelRoomMainPolicy.SameAction("table-one-action", "table-one-action"));
        Assert.False(DuelRoomMainPolicy.SameAction("table-one-action", "table-two-action"));
        Assert.False(DuelRoomMainPolicy.SameAction("", ""));
    }

    [Theory]
    [InlineData("Room.Main.member.data.category.list.0.body.11.name", "Room.Main.member.data.category.list.0.body.11")]
    [InlineData("Room.Main.member.data.category.list.1", "")]
    [InlineData("Room.Main.member.data.category.list.10.body.1", "")]
    [InlineData("Room.Main.replay.data.category.list.0.body.1", "")]
    public void MemberRowPathsStayInTheCurrentMemberCategory(string input, string expected) =>
        Assert.Equal(expected, DuelRoomMainPolicy.MemberRowPath(input));

    [Fact]
    public void VisibleCountsDoNotTreatUnlabelledNumbersAsWinsAndLosses()
    {
        Assert.Equal((null, null), DuelRoomMainPolicy.MemberCounts(new[] { "1234", "0", "1" }));
        Assert.Equal((0, 12), DuelRoomMainPolicy.MemberCounts(new[] { "勝", "0", "敗：12" }));
        Assert.Equal((12, 0), DuelRoomMainPolicy.MemberCounts(new[] { "12勝 ／ 0敗" }));
        Assert.Equal((0, null), DuelRoomMainPolicy.MemberCounts(new[] { "勝 0", "失敗", "999" }));
    }

    [Theory]
    [InlineData("Room.Main.replay.data.list.0", "Room.Main.replay.data.list.0")]
    [InlineData("$.Room.Main.replay.data.list.24.playerR.card", "Room.Main.replay.data.list.24")]
    [InlineData("Room.MainPage.data.body.replay", null)]
    [InlineData("Room.Main.member.data.list.0", null)]
    [InlineData("Room.Main.replay.data.list.1a", null)]
    public void ReplayLabelsUseOnlyTheirBoundRecord(string input, string expected) =>
        Assert.Equal(expected, DuelRoomMainPolicy.ReplayRowPath(input));

    [Fact]
    public void TheSamePlayersCanHaveDifferentReplayTimes()
    {
        string path = "Room.Main.replay.data.list.0";
        Assert.True(DuelRoomMainPolicy.ReplayRowsMatch(path, path, "A VS B", "A VS B", "12/12 09:00", "12/12 09:00"));
        Assert.False(DuelRoomMainPolicy.ReplayRowsMatch(path, path, "A VS B", "A VS B", "12/12 09:00", "12/12 09:03"));
        Assert.False(DuelRoomMainPolicy.ReplayRowsMatch(path, path + "1", "A VS B", "A VS B", "12/12 09:00", "12/12 09:00"));
    }

    [Theory]
    [InlineData(20, 20, 30, 20, false)]
    [InlineData(20, 30, 30, 20, false)]
    [InlineData(20, 30, 30, 30, true)]
    [InlineData(30, 30, 30, 30, true)]
    [InlineData(20, 20, 0, 20, false)]
    [InlineData(20, 30, 0, 30, true)]
    [InlineData(0, 0, 30, 0, false)]
    public void OnlyReadAnOpenedReplayCardAfterItsIdentitySettles(
        int previous, int current, int expected, int last, bool ready) =>
        Assert.Equal(ready, DuelRoomMainPolicy.ReplayCardReady(previous, current, expected, last));

    [Fact]
    public void ShareAndSaveRequireIndependentNativeEvidence()
    {
        Assert.Equal("room_replay_share", DuelRoomMainPolicy.ReplayAction("分享", "分享", "", false));
        Assert.Equal("room_replay_share", DuelRoomMainPolicy.ReplayAction("", "分享", "", true));
        Assert.Equal("room_replay_save", DuelRoomMainPolicy.ReplayAction("儲存", "分享", "儲存", false));
        Assert.Null(DuelRoomMainPolicy.ReplayAction("", "分享", "儲存", true));
        Assert.Null(DuelRoomMainPolicy.ReplayAction("", "分享", "", false));
    }
}
