using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class ResultRewardSpeechTests
{
    [Fact]
    public void RewardNamesAndNextPrecedeCountInOneUtterance()
    {
        Assert.Equal("評分獎勵. 金幣 ×100. 白骨 ×1. 下一個. 共 2 個項目",
            ResultPagePolicy.JoinSpeech(null, "評分獎勵. 金幣 ×100. 白骨 ×1",
                "下一個", "共 2 個項目"));
    }

    [Fact]
    public void LoneNextNeedsNoCount()
    {
        Assert.Equal("角色等級 12. 目前經驗值 475. 本場獲得經驗值 500. 下一個",
            ResultPagePolicy.JoinSpeech("角色等級 12. 目前經驗值 475. 本場獲得經驗值 500",
                "", "下一個", null));
    }

    [Fact]
    public void HintAnnouncesOncePerVisibleLevelUpAndNeverOnNormalSettlement()
    {
        var hint = new ResultLevelUpHint();
        Assert.False(hint.Observe(false));
        Assert.True(hint.Observe(true));
        Assert.False(hint.Observe(true));
        Assert.False(hint.Observe(false));
        Assert.True(hint.Observe(true));
        hint.Reset();
        Assert.True(hint.Observe(true));
    }
}