using System.Linq;
using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomPeopleTests
{
    private const string People = "Room.CreatePage.data.category.reg.list.people";
    private const string Timer = "Room.CreatePage.data.category.reg.list.wait";

    [Fact]
    public void APeopleListCannotBeAnnouncedAsATimerEvenIfNativeArraysWereReused()
    {
        var labels = Enumerable.Range(2, 49).Select(n => n.ToString()).ToArray();
        Assert.True(DuelRoomPickerPolicy.Matches(People, labels, labels));
        Assert.False(DuelRoomPickerPolicy.Matches(Timer, labels, labels));
    }

    [Fact]
    public void TimerChoicesCannotBeNamedAsPeople()
    {
        var labels = new[] { "100", "210", "600" };
        Assert.True(DuelRoomPickerPolicy.Matches(Timer, labels, labels));
        Assert.False(DuelRoomPickerPolicy.Matches(People, labels, labels));
    }

    [Theory]
    [InlineData("1", "2", "3")]
    [InlineData("2", "4", "5")]
    [InlineData("2", "2", "3")]
    public void UnverifiedPeopleShapesAreNotGuessed(string a, string b, string c) =>
        Assert.False(DuelRoomPickerPolicy.OptionsBelongToField(People, new[] { a, b, c }));

    [Fact]
    public void PartialOrReorderedRenderedRowsDoNotReplaceNativeTargets()
    {
        Assert.False(DuelRoomPickerPolicy.Matches(People, new[] { "2", "3", "4" }, new[] { "2", "4", "3" }));
        Assert.False(DuelRoomPickerPolicy.Matches(People, new[] { "2", "3", "4" }, new[] { "2", "3" }));
    }
}
