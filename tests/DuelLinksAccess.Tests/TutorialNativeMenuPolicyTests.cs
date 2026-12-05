using Xunit;
namespace DuelLinksAccess.Tests;
public class TutorialNativeMenuPolicyTests
{
    [Theory]
    [InlineData(true,10,0,4,11219,8,true,true)]
    [InlineData(true,8,0,4,11134,4,true,true)]
    [InlineData(false,10,0,4,11219,8,true,false)]
    [InlineData(true,13,0,4,11219,8,true,false)]
    [InlineData(true,16,0,4,11219,8,true,false)]
    [InlineData(true,10,1,4,11219,8,true,false)]
    [InlineData(true,10,0,0,11219,8,true,false)]
    [InlineData(true,10,0,4,0,8,true,false)]
    [InlineData(true,10,0,4,11219,0,true,false)]
    [InlineData(true,10,0,4,11219,12,true,false)]
    [InlineData(true,10,0,4,11219,8,false,false)]
    public void OnlyOpenAnIdentifiedLocalFieldCardWithExactTutorialAction(bool local,int position,int index,int uid,int card,uint mask,bool bound,bool expected)
        => Assert.Equal(expected,TutorialNativeMenuPolicy.CanOpen(local,position,index,uid,card,mask,bound));
    [Theory]
    [InlineData(4,4,8,8,true,true,true)]
    [InlineData(4,6,8,8,true,true,false)]
    [InlineData(4,4,0,8,true,true,false)]
    [InlineData(4,4,4,8,true,true,false)]
    [InlineData(4,4,8,8,false,true,false)]
    [InlineData(4,4,8,8,true,false,false)]
    public void RequireSameCardArrowAndSelectionAtConfirmation(int uid,int current,uint allowed,uint mask,bool arrow,bool selected,bool expected)
        => Assert.Equal(expected,TutorialNativeMenuPolicy.StillCurrent(uid,current,allowed,mask,arrow,selected));

    [Theory]
    [InlineData(16,16,true,2,0,8,true)]
    [InlineData(0,16,true,2,0,8,false)]
    [InlineData(16,17,true,2,0,8,false)]
    [InlineData(16,16,false,2,0,8,false)]
    [InlineData(16,16,true,16,0,8,false)]
    [InlineData(16,16,true,2,1,8,false)]
    [InlineData(16,16,true,2,0,4,false)]
    [InlineData(16,16,true,2,0,12,false)]
    public void OnlyPreviouslyConfirmedMaximumCardCanUseContinuation(int prior,int current,bool local,int position,int slot,uint mask,bool expected)
        => Assert.Equal(expected,TutorialNativeMenuPolicy.IsMaximumContinuation(prior,current,local,position,slot,mask));

    [Theory]
    [InlineData(false,true,true,true)]
    [InlineData(false,true,false,false)]
    [InlineData(false,false,true,false)]
    [InlineData(true,true,false,true)]
    [InlineData(true,false,true,true)]
    [InlineData(true,false,false,false)]
    public void ContinuationRequiresSameArrowOrVerifiedNativeCommandRetarget(bool continuation,bool same,bool own,bool expected)
        => Assert.Equal(expected,TutorialNativeMenuPolicy.MatchesArrow(continuation,same,own));
}
