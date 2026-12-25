using System.Collections.Generic;
using Xunit;

namespace DuelLinksAccess.Tests;

public class GateExperienceSpeechTests
{
    [Theory]
    [InlineData("獎勵倍數 ：x 3", "(+500×3)", "1500")]
    [InlineData("Reward Multiplier: x 2", "(+1,000 x 2)", "2000")]
    public void DefersMultipliedExperienceAndAnnouncesActualEarnedAmount(string banner, string gain, string earned)
    {
        var captured = new List<string>();
        bool transition = false;
        string body = ResultPagePolicy.Compose(ResultExperienceLabels.Apply(
            new[] { banner, "角色等級", "8", "1750", gain, "下一個" },
            "角色等級 {0}", "目前經驗值 {0}", "本場獲得經驗值 {0}",
            captured.Add, () => transition = true));
        Assert.Equal(banner, body);
        Assert.False(transition);
        string speech = Assert.Single(captured);
        Assert.Equal("角色等級 8. 目前經驗值 1750. 本場獲得經驗值 " + earned, speech);
        var settle = new ResultExperienceAnnouncement();
        Assert.False(settle.Observe(speech, false, 0));
        Assert.False(settle.Observe(speech, true, 0.25f));
        Assert.False(settle.Observe(speech, true, 0.5f));
        Assert.False(settle.Observe(speech, true, 0.75f));
        Assert.True(settle.Observe(speech, true, 1f));
        Assert.False(settle.Observe(speech, true, 1.25f));
    }

    [Fact]
    public void SuppressesMultipliedLevelUpTupleAndRetainsEscapeHintTrigger()
    {
        var captured = new List<string>();
        var hint = new ResultLevelUpHint();
        int announcements = 0;
        for (int i = 0; i < 2; i++)
        {
            string body = ResultPagePolicy.Compose(ResultExperienceLabels.Apply(
                new[] { "角色等級", "8", "8", "1200", "(+500×3)", "下一個" },
                "角色等級 {0}", "目前經驗值 {0}", "本場獲得經驗值 {0}",
                captured.Add, () => { if (hint.Observe(true)) announcements++; }));
            Assert.Equal("", body);
        }
        Assert.Empty(captured);
        Assert.Equal(1, announcements);
    }
}