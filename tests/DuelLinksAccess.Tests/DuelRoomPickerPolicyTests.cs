using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomPickerPolicyTests
{
    private const string Timer = "Room.CreatePage.data.category.reg.list.wait";
    private const string Limit = "Room.CreatePage.data.category.reg.list.limit";

    [Theory]
    [InlineData(Timer)]
    [InlineData(Limit)]
    [InlineData("Room.CreatePage.data.category.room.list.entry_rule")]
    public void OnlyNativeMatchingLabelsAreRebound(string field)
    {
        string[] values = field == Timer ? new[] { "100", "210", "600" } : new[] { "有", "無" };
        Assert.True(DuelRoomPickerPolicy.Matches(field, values, values));
        Assert.False(DuelRoomPickerPolicy.Matches(field, new[] { "有", "無" }, new[] { "無", "有" }));
        Assert.False(DuelRoomPickerPolicy.Matches(field, new[] { "有", "無" }, new[] { "有" }));
    }

    [Theory]
    [InlineData("Shop.CreatePage.data.category.reg.list.wait")]
    [InlineData("Room.SearchPage.data.category.reg.list.wait")]
    [InlineData("Room.CreatePage.data.category.reg.list.wait.btn")]
    [InlineData(null)]
    public void SameNumbersOnAnotherControlAreNotEnoughToIdentifyTheTimer(string field) =>
        Assert.False(DuelRoomPickerPolicy.Matches(field, new[] { "100", "210", "600" }, new[] { "100", "210", "600" }));

    [Fact]
    public void EmptyTemplateAndDuplicateLabelsCannotShiftTheTargets()
    {
        Assert.False(DuelRoomPickerPolicy.Matches(Timer, new[] { "100", "210", "600" }, new[] { "", "100", "210", "600" }));
        Assert.False(DuelRoomPickerPolicy.Matches(Limit, new[] { "有", "有" }, new[] { "有", "有" }));
    }

    [Fact]
    public void VisibleNamesArePreservedAndOnlyCheckedRowsGetAState()
    {
        Assert.Equal("解除限制1", DuelRoomPickerPolicy.Label("解除限制1", false));
        Assert.Equal(Loc.Get("deck_auto_selected", "210"), DuelRoomPickerPolicy.Label("210", true));
    }

    [Fact]
    public void AmbiguousSourceMustNotBeGuessed()
    {
        Assert.Equal(-1, DuelRoomPickerPolicy.UniqueCandidate(new[] { true, false, true }));
        Assert.Equal(-1, DuelRoomPickerPolicy.UniqueCandidate(new[] { false, false }));
        Assert.Equal(1, DuelRoomPickerPolicy.UniqueCandidate(new[] { false, true }));
    }
}
