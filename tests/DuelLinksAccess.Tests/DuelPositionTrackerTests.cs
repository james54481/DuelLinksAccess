using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelPositionTrackerTests
{
    public DuelPositionTrackerTests()
    {
        DuelPositionTracker.Reset();
    }

    [Fact]
    public void Reset_ClearsTrackedPositions()
    {
        DuelPositionTracker.SetDefense(42);

        DuelPositionTracker.Reset();

        Assert.Null(DuelPositionTracker.IsDefense(42));
    }

    [Fact]
    public void SetAndToggle_UpdateKnownPosition()
    {
        DuelPositionTracker.SetAttack(42);
        Assert.False(DuelPositionTracker.IsDefense(42));

        DuelPositionTracker.Toggle(42);

        Assert.True(DuelPositionTracker.IsDefense(42));
    }

    [Fact]
    public void ApplyPositionChange_UsesObservedLivePosition()
    {
        bool? result = DuelPositionTracker.ApplyPositionChange(
            42, observedIsDefense: false);

        Assert.False(result);
        Assert.False(DuelPositionTracker.IsDefense(42));
    }

    [Fact]
    public void ApplyPositionChange_TogglesKnownPositionWithoutObservation()
    {
        DuelPositionTracker.SetDefense(42);

        bool? result = DuelPositionTracker.ApplyPositionChange(
            42, observedIsDefense: null);

        Assert.False(result);
    }

    [Fact]
    public void ApplyPositionChange_DoesNotGuessUnknownPosition()
    {
        bool? result = DuelPositionTracker.ApplyPositionChange(
            42, observedIsDefense: null);

        Assert.Null(result);
        Assert.Null(DuelPositionTracker.IsDefense(42));
    }

    [Theory]
    [InlineData(42, 42, false, true, false, false, true)]
    [InlineData(42, 42, true, false, false, false, false)]
    [InlineData(42, 42, true, true, false, false, null)]
    [InlineData(42, 42, true, true, true, false, null)]
    [InlineData(42, 42, false, false, true, true, false)]
    [InlineData(42, 42, true, true, false, true, null)]
    [InlineData(42, 43, true, false, true, true, null)]
    [InlineData(0, 42, true, false, true, true, null)]
    [InlineData(42, 42, true, null, true, true, null)]
    public void PositionAnnouncementsUseObservedCurrentCardInsteadOfTogglingCache(
        int expected, int actual, bool? before, bool? observed, bool update,
        bool deadline, bool? result)
        => Assert.Equal(result, DuelPositionTracker.ConfirmNativeChange(expected, actual,
            before, observed, update, deadline));

    [Fact]
    public void SpellChangesToDefenseAndOpponentChangesBackToAttack()
    {
        DuelPositionTracker.SetAttack(42);
        var first = DuelPositionTracker.ConfirmNativeChange(42, 42, false, true, true, false);
        Assert.True(DuelPositionTracker.ApplyPositionChange(42, first));
        var second = DuelPositionTracker.ConfirmNativeChange(42, 42, true, false, true, false);
        Assert.False(DuelPositionTracker.ApplyPositionChange(42, second));
        Assert.False(DuelPositionTracker.IsDefense(42));
    }

    [Fact]
    public void InvalidUniqueId_IsNeverTracked()
    {
        DuelPositionTracker.SetDefense(0);

        Assert.Null(DuelPositionTracker.IsDefense(0));
    }
}
