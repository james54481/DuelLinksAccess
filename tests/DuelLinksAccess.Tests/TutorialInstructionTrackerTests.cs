using Xunit;

namespace DuelLinksAccess.Tests;
public class TutorialInstructionTrackerTests
{
    [Fact]
    public void ReadsChangedStepsButNotRepeatedPollsOrBriefDisappearance()
    {
        var tracker = new TutorialInstructionTracker();
        Assert.False(tracker.Observe(" ", out _, 0f));
        Assert.True(tracker.Observe("Select a monster.", out var first, 0f));
        Assert.Equal("Select a monster.", first);
        Assert.False(tracker.Observe(" Select   a monster.\r\n", out _, 0f));
        Assert.False(tracker.Observe(null, out _, 0f));
        Assert.False(tracker.Observe("Select a monster.", out _, 0f));
        Assert.True(tracker.Observe("Advance to battle.", out _, 0f));
        Assert.True(tracker.Observe("Select a monster.", out _, 0f));
    }

    [Fact]
    public void ReadsTheSameOpeningInstructionInTheNextDuel()
    {
        var tracker = new TutorialInstructionTracker();
        Assert.True(tracker.Observe("再次嘗試連結召喚吧。", out var text, 0f));
        Assert.Equal("再次嘗試連結召喚吧。", text);
        Assert.False(tracker.Observe("再次嘗試連結召喚吧。", out _, 0f));
        tracker.Reset();
        Assert.True(tracker.Observe("再次嘗試連結召喚吧。", out _, 0f));
    }

    [Fact]
    public void SuppressesOnlyTheGenericCueImmediatelyAfterANewInstruction()
    {
        var tracker = new TutorialInstructionTracker();
        Assert.False(tracker.HasRecentInstruction(10f));
        Assert.True(tracker.Observe("Retry the Link Summon.", out _, 10f));
        Assert.True(tracker.HasRecentInstruction(10.007f));
        Assert.False(tracker.Observe("Retry the Link Summon.", out _, 10.9f));
        Assert.False(tracker.HasRecentInstruction(11f));
        Assert.True(tracker.Observe("Continue to battle.", out _, 12f));
        Assert.True(tracker.HasRecentInstruction(12f));
        tracker.Reset();
        Assert.False(tracker.HasRecentInstruction(12.007f));
    }

}
