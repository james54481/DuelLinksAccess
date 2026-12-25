using Xunit;
namespace DuelLinksAccess.Tests;

public class LevelUpRewardSpeechTests
{
    [Fact]
    public void RewardPrecedesContinueHintAndIsOnlyAnnouncedOnce()
    {
        var speech = new ResultLevelUpRewardSpeech();
        Assert.Null(speech.Observe(true, 0, null, "按 Esc 鍵繼續。"));
        Assert.Equal("寶石 ×50. 按 Esc 鍵繼續。",
            speech.Observe(true, .5f, "寶石 ×50", "按 Esc 鍵繼續。"));
        Assert.Null(speech.Observe(true, .75f, "寶石 ×50", "按 Esc 鍵繼續。"));
        Assert.Null(speech.Observe(false, 1, null, null));
        Assert.Equal("金幣 ×100. 按 Esc 鍵繼續。",
            speech.Observe(true, 3, "金幣 ×100", "按 Esc 鍵繼續。"));
    }

    [Fact]
    public void MissingRewardDoesNotLoseContinueHintOrGuessAnItem()
    {
        var speech = new ResultLevelUpRewardSpeech();
        Assert.Null(speech.Observe(true, 0, null, "按 Esc 鍵繼續。"));
        Assert.Equal("按 Esc 鍵繼續。", speech.Observe(true, 1.5f, null, "按 Esc 鍵繼續。"));
        Assert.Null(speech.Observe(true, 2, null, "按 Esc 鍵繼續。"));
    }

    [Fact]
    public void QuantityMustBeUnambiguousWithinRewardOverlay()
    {
        Assert.Equal(50, ResultLevelUpRewardSpeech.UniqueQuantity(new[] { "等級上升", "50", "×50" }));
        Assert.Null(ResultLevelUpRewardSpeech.UniqueQuantity(new[] { "50", "9", "(+500×3)" }));
        Assert.Null(ResultLevelUpRewardSpeech.UniqueQuantity(new[] { "Lv. 9", "0", "+500" }));
    }
}