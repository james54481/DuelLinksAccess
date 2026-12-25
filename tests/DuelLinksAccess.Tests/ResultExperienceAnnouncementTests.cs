using Xunit;
namespace DuelLinksAccess.Tests
{
    public sealed class ResultExperienceAnnouncementTests
    {
        [Fact]
        public void LoggedPreAnimationValueDoesNotSpeakAndFinalValueSpeaksOnlyOnce()
        {
            var a = new ResultExperienceAnnouncement();
            Assert.False(a.Observe("4 / 200 / +500", false, 0f));
            Assert.False(a.Observe("4 / 200 / +500", false, 5.75f));
            Assert.Null(a.Spoken);
            Assert.False(a.Observe("4 / 700 / +500", true, 6f));
            Assert.False(a.Observe("4 / 700 / +500", true, 6.25f));
            Assert.False(a.Observe("4 / 700 / +500", true, 6.5f));
            Assert.True(a.Observe("4 / 700 / +500", true, 6.75f));
            Assert.False(a.Observe("4 / 700 / +500", true, 7f));
            Assert.Equal("4 / 700 / +500", a.Spoken);
        }

        [Fact]
        public void WaitsThroughLevelChangeEvenWhenAdvanceIsAlreadyReady()
        {
            var a = new ResultExperienceAnnouncement();
            Assert.False(a.Observe("8 / 1200 / +1700", true, 0f));
            Assert.False(a.Observe("8 / 1200 / +1700", true, .25f));
            Assert.False(a.Observe("8 / 258 / +1700", true, .5f));
            Assert.False(a.Observe("8 / 258 / +1700", true, .75f));
            Assert.False(a.Observe("8 / 258 / +1700", true, 1f));
            Assert.True(a.Observe("8 / 258 / +1700", true, 1.25f));
            Assert.False(a.Observe("8 / 258 / +1700", true, 1.5f));
        }

        [Fact]
        public void LostReadinessDiscardsCandidateAndResetAllowsAnotherDuel()
        {
            var a = new ResultExperienceAnnouncement();
            Assert.False(a.Observe("XP", true, 0f));
            Assert.False(a.Observe("XP", true, .25f));
            Assert.False(a.Observe("XP", false, .5f));
            Assert.False(a.Observe("XP", true, .75f));
            Assert.False(a.Observe("XP", true, 1f));
            Assert.False(a.Observe("XP", true, 1.25f));
            Assert.True(a.Observe("XP", true, 1.5f));
            a.Reset();
            Assert.Null(a.Spoken);
            Assert.False(a.Observe("XP", true, 0f));
            Assert.False(a.Observe("XP", true, .3f));
            Assert.True(a.Observe("XP", true, .6f));
        }

        [Fact]
        public void DoesNotCountTimeSpentNotObservingTheScreen()
        {
            var a = new ResultExperienceAnnouncement();
            Assert.False(a.Observe("XP", true, 0f));
            Assert.False(a.Observe("XP", true, .25f));
            Assert.False(a.Observe("XP", true, 5f));
            Assert.False(a.Observe("XP", true, 5.3f));
            Assert.True(a.Observe("XP", true, 5.6f));
        }

        [Theory]
        [InlineData("下一個", true)]
        [InlineData("Next", true)]
        [InlineData("確定", true)]
        [InlineData("WATCH AGAIN", false)]
        [InlineData("Rate", false)]
        [InlineData(null, false)]
        public void RecognizesOnlyProgressControls(string label, bool expected)
            => Assert.Equal(expected, ResultExperienceAnnouncement.IsReadyButton(label));

        [Fact]
        public void RecordedLevelUpSuppressesOnlyTransientTupleAndReadsFinalOnce()
        {
            var a = new ResultExperienceAnnouncement();
            (string Body, string Xp, bool Transition) Parse(params string[] values)
            {
                var deferred = new System.Collections.Generic.List<string>();
                bool transition = false;
                string body = ResultPagePolicy.Compose(ResultExperienceLabels.Apply(values,
                    "角色等級 {0}", "目前經驗值 {0}", "本場獲得經驗值 {0}",
                    deferred.Add, () => transition = true));
                return (body, string.Join(". ", deferred), transition);
            }
            var mid = Parse("角色等級", "11", "11", "2500", "(+500)", "評分獎勵", "1", "1");
            Assert.Equal("評分獎勵. 1. 1", mid.Body);
            Assert.Empty(mid.Xp);
            Assert.True(mid.Transition);

            // Underlying valid values can coexist with the animation's texts;
            // seeing those values or an enabled underlying control isn't enough.
            var mixed = Parse("角色等級", "11", "475", "(+500)", "角色等級", "11", "11", "2500", "(+500)");
            Assert.True(mixed.Transition);
            Assert.NotEmpty(mixed.Xp);
            Assert.False(a.Observe(mixed.Xp, !mixed.Transition, 0f));
            Assert.False(a.Observe(mixed.Xp, !mixed.Transition, 2f));

            var final = Parse("角色等級", "11", "475", "(+500)", "下一個");
            Assert.False(final.Transition);
            Assert.Equal("角色等級 11. 目前經驗值 475. 本場獲得經驗值 500", final.Xp);
            Assert.False(a.Observe(final.Xp, !final.Transition, 3f));
            Assert.False(a.Observe(final.Xp, !final.Transition, 3.3f));
            Assert.True(a.Observe(final.Xp, !final.Transition, 3.6f));
            Assert.Equal(final.Xp, a.Spoken);
            Assert.False(a.Observe(final.Xp, !final.Transition, 4f));
        }

        [Fact]
        public void LegitimateCurrentXpEqualToLevelIsNotMistakenForAnAnimation()
        {
            var deferred = new System.Collections.Generic.List<string>();
            bool transition = false;
            string body = ResultPagePolicy.Compose(ResultExperienceLabels.Apply(
                new[] { "角色等級", "11", "11", "(+500)", "評分獎勵", "1", "1" },
                "等級 {0}", "目前 {0}", "獲得 {0}", deferred.Add, () => transition = true));
            Assert.False(transition);
            Assert.Equal("等級 11. 目前 11. 獲得 500", Assert.Single(deferred));
            Assert.Equal("評分獎勵. 1. 1", body);
        }

        [Fact]
        public void DeferredExperienceDoesNotSuppressScoresOrRewards()
        {
            var deferred = new System.Collections.Generic.List<string>();
            string other = ResultPagePolicy.Compose(ResultExperienceLabels.Apply(
                new[] { "決鬥勝利", "角色等級", "8", "258", "(+1700)", "評分獎勵", "4", "4", "角色升級獎勵", "50", "下一個" },
                "角色等級 {0}", "目前經驗值 {0}", "本場獲得經驗值 {0}", deferred.Add));
            Assert.Equal("決鬥勝利. 評分獎勵. 4. 4", other);
            Assert.Equal("角色等級 8. 目前經驗值 258. 本場獲得經驗值 1700", Assert.Single(deferred));
        }
    }
}
