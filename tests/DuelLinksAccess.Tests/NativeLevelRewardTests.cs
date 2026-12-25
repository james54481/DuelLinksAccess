using System.Linq;
using Xunit;
namespace DuelLinksAccess.Tests;

public sealed class NativeLevelRewardTests
{
    [Theory]
    [InlineData("Chara.702.itemDic.10", 10, 10, true)]
    [InlineData("Chara.702.itemDic.9", 9, 10, false)]
    [InlineData("Chara.702.itemDic.11", 11, 10, false)]
    [InlineData("Chara.702.itemDic.11", 10, 10, false)]
    [InlineData("Chara.702.itemDic.10.name", 10, 10, false)]
    [InlineData("Result.702.itemDic.10", 10, 10, false)]
    public void UsesOnlyNativeRewardRowOfReachedLevel(string path, int bound, int reached, bool expected)
        => Assert.Equal(expected, ResultLevelUpRewardSpeech.MatchesGrantedLevel(path, bound, reached));

    [Fact]
    public void ReachedLevelComesFromTransitionNotFinalLevel()
    {
        int level = 0;
        var first = new[] { "角色等級", "10", "10", "2600", "(+500×3)" };
        var final = new[] { "角色等級", "10", "650", "(+500×3)" };
        Assert.Empty(ResultExperienceLabels.Apply(first,"等級 {0}","目前 {0}","獲得 {0}", _ => {}, () => {}, n => level = n).ToArray());
        Assert.Equal(10, level);
        level = 0;
        Assert.Empty(ResultExperienceLabels.Apply(final,"等級 {0}","目前 {0}","獲得 {0}", _ => {}, () => {}, n => level = n).ToArray());
        Assert.Equal(0, level);
    }
}