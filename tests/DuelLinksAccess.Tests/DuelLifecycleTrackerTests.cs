using Xunit;
namespace DuelLinksAccess.Tests;
public class DuelLifecycleTrackerTests
{
    [Theory]
    [InlineData("HtjsonPage")] [InlineData("Single")]
    public void ReturnWithoutDuelEndClearsOnlyAfterStableMenu(string page)
    {
        var tracker = new DuelLifecycleTracker();
        tracker.Observe(true,true,true,"DuelClient",0);
        Assert.False(tracker.Observe(true,true,false,page,1));
        Assert.False(tracker.Observe(true,true,false,page,1.4f));
        Assert.True(tracker.Observe(true,true,false,page,1.6f));
    }
    [Theory]
    [InlineData("DuelClient")] [InlineData("TutorialArrow")]
    [InlineData("ConfirmDialog")] [InlineData("DuelEndMessage")]
    [InlineData("Standby")] [InlineData("")] [InlineData(null)]
    public void DoesNotInferExitFromDialogResultOrLoading(string name)
    {
        var tracker = new DuelLifecycleTracker();
        tracker.Observe(true,true,true,"DuelClient",0);
        Assert.False(tracker.Observe(true,true,false,name,0));
        Assert.False(tracker.Observe(true,true,false,name,20));
    }
    [Theory]
    [InlineData(true,true,true)]
    [InlineData(true,false,false)]
    [InlineData(false,true,false)]
    public void PreservesLiveDuelOrUnknownState(bool inDuel,bool known,bool duelPresent)
    {
        var tracker = new DuelLifecycleTracker();
        tracker.Observe(true,true,true,"DuelClient",0);
        Assert.False(tracker.Observe(inDuel,known,duelPresent,"HtjsonPage",1));
        Assert.False(tracker.Observe(inDuel,known,duelPresent,"HtjsonPage",30));
    }
    [Fact]
    public void TemporaryAbsenceIsResetWhenDuelReturns()
    {
        var tracker = new DuelLifecycleTracker();
        tracker.Observe(true,true,true,"DuelClient",0);
        Assert.False(tracker.Observe(true,true,false,"Single",1));
        Assert.False(tracker.Observe(true,true,true,"DuelClient",1.2f));
        Assert.False(tracker.Observe(true,true,false,"Single",10));
        Assert.False(tracker.Observe(true,true,false,"Single",10.2f));
        Assert.True(tracker.Observe(true,true,false,"Single",10.6f));
    }
    [Fact]
    public void ChangedMenuUnknownSnapshotAndClockResetRestartDebounce()
    {
        var tracker = new DuelLifecycleTracker();
        tracker.Observe(true,true,true,"DuelClient",0);
        Assert.False(tracker.Observe(true,true,false,"HtjsonPage",1));
        Assert.False(tracker.Observe(true,true,false,"Single",1.4f));
        Assert.False(tracker.Observe(true,true,false,"Single",1.7f));
        Assert.False(tracker.Observe(true,false,false,"Single",2));
        Assert.False(tracker.Observe(true,true,false,"Single",3));
        Assert.False(tracker.Observe(true,true,false,"Single",0));
        Assert.False(tracker.Observe(true,true,false,"Single",float.NaN));
        Assert.False(tracker.Observe(true,true,false,"Single",10));
        Assert.True(tracker.Observe(true,true,false,"Single",10.6f));
    }

    [Fact]
    public void EarlyDuelStartDoesNotTreatLoadingHomeAsExit()
    {
        var tracker = new DuelLifecycleTracker();
        Assert.False(tracker.Observe(true,true,false,"Single",1));
        Assert.False(tracker.Observe(true,true,false,"Single",30));
        Assert.False(tracker.Observe(true,true,true,"DuelClient",31));
        Assert.False(tracker.Observe(true,true,false,"Single",32));
        Assert.True(tracker.Observe(true,true,false,"Single",32.6f));
    }
    [Fact]
    public void ResetPreventsPriorDuelFromAuthorizingNextSessionExit()
    {
        var tracker = new DuelLifecycleTracker();
        tracker.Observe(true,true,true,"DuelClient",1);
        tracker.Reset();
        Assert.False(tracker.Observe(true,true,false,"Single",2));
        Assert.False(tracker.Observe(true,true,false,"Single",30));
    }
}
