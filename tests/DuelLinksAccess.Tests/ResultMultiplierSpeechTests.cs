using System.Linq;
using Xunit;
namespace DuelLinksAccess.Tests;

public class ResultMultiplierSpeechTests
{
    private const string Banner = "獎勵倍數\u00a0：x\u00a03";
    private const string XP = "角色等級 10. 目前經驗值 650. 本場獲得經驗值 1500";
    private static (string Body, string Experience, bool BareBanner) Compose(string[] values,
        string xp = "", string factor = null) =>
        ResultPagePolicy.ComposeNative(values, xp, factor, "獎勵 {0} 倍", "經驗值 {0} 倍");

    [Fact]
    public void ExperienceAndBannerInSameUtteranceAndLateBannerDoesNotRepeat()
    {
        var ready = Compose(new[] { Banner, "下一個" }, XP, "3");
        Assert.Equal("", ready.Body);
        Assert.Equal("獎勵 3 倍. " + XP + ". 下一個",
            ResultPagePolicy.JoinSpeech(ready.Experience, ready.Body, "下一個", null));
        var later = Compose(new[] { Banner, "下一個" });
        Assert.True(later.BareBanner);
        Assert.Equal("", later.Experience);
    }

    [Fact]
    public void ScorePageRetainsItsNormalMultiplierAndScores()
    {
        var score = Compose(new[] { Banner, "[決鬥評分]", "2600", "下一個" });
        Assert.False(score.BareBanner);
        Assert.Equal(Banner + ". [決鬥評分]. 2600", score.Body);
    }

    [Fact]
    public void GainFactorCanBeReadWithoutInferringARewardMultiplier()
    {
        string factor = null;
        ResultExperienceLabels.Apply(new[] { "角色等級", "10", "650", "(+500×3)" },
            "角色等級 {0}", "目前經驗值 {0}", "本場獲得經驗值 {0}",
            _ => {}, onExperienceMultiplier: s => factor = s).ToArray();
        Assert.Equal("經驗值 3 倍. " + XP, Compose(new[] { "下一個" }, XP, factor).Experience);
        Assert.Equal(XP, Compose(new[] { "下一個" }, XP).Experience);
    }
}