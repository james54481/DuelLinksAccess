using System;
using DuelLinksAccess;
using Xunit;

public class GateRewardRateCostTests
{
    [Theory]
    [InlineData("□24 □7","24","7")]
    [InlineData("□64 □28","64","28")]
    [InlineData("□12 □12","12","12")]
    [InlineData("□1,000 □0","1,000","0")]
    public void SharedNativeAmountsKeepBothSlots(string native, string first, string second)
    {
        Assert.Equal(new[] {(1,first),(2,second)}, GateCostPolicy.RewardCosts(
            new[] {(2,30f),(1,10f)}, new[] {("x 1",0f),(native,20f)}));
    }

    [Fact]
    public void SeparateColumnsAndOutOfOrderComponents()
    {
        Assert.Equal(new[] {(3,"48"),(2,"14")}, GateCostPolicy.RewardCosts(
            new[] {(2,30f),(3,10f)},new[] {("14",40f),("×2",0f),("48",20f)}));
    }

    [Fact]
    public void ASecondUnidentifiedItemDoesNotShiftNames()
    {
        Assert.Equal(new[] {(0,"24"),(0,"7")},GateCostPolicy.RewardCosts(
            new[] {(5,10f)}, new[] {("□24 □7",20f)}));
    }

    [Fact]
    public void AmbiguousColumnsDoNotInventAssociation()
    {
        Assert.Equal(new[] {(0,"24"),(0,"7")},GateCostPolicy.RewardCosts(
            new[] {(1,10f),(2,20f)}, new[] {("24",30f),("7",40f)}));
    }

    [Fact]
    public void SingleItemAndCheckMarkIgnoredAsText()
    {
        Assert.Equal(new[] {(7,"3")},GateCostPolicy.RewardCosts(
            new[] {(7,5f)},new[] {("x 3",0f),("□3",10f),("✓",90f)}));
    }

    [Fact]
    public void UnknownCountsAreNotInferredFromMultiplier()
    {
        Assert.Empty(GateCostPolicy.RewardCosts(new[] {(7,5f)},new[] {("x 3",0f),("20／70",10f)}));
    }
}
