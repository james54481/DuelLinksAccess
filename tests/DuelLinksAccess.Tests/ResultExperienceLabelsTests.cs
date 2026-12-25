using Xunit;
namespace DuelLinksAccess.Tests
{
    public class ResultExperienceLabelsTests
    {
        private static string Format(params string[] values) => ResultPagePolicy.Compose(
            ResultExperienceLabels.Apply(values, "角色等級 {0}", "目前經驗值 {0}", "本場獲得經驗值 {0}"));
        [Theory]
        [InlineData("7", "1300", "(+500)", "角色等級 7. 目前經驗值 1300. 本場獲得經驗值 500")]
        [InlineData("39", "11,925", "(+750)", "角色等級 39. 目前經驗值 11,925. 本場獲得經驗值 750")]
        [InlineData("7", "0", "(+0)", "角色等級 7. 目前經驗值 0. 本場獲得經驗值 0")]
        public void LabelsObservedExperienceFieldsWithoutRecalculating(string level, string xp, string gain, string expected)
            => Assert.Equal(expected, Format("角色等級", level, xp, gain));
        [Fact]
        public void PreservesRepeatedQuantitiesAndSuppressesFutureRewardStrip()
            => Assert.Equal("角色等級 7. 目前經驗值 1300. 本場獲得經驗值 500. 4. 4",
                Format("角色等級", "7", "1300", "(+500)", "4", "4", "角色升級獎勵", "50", "下一個"));
        [Fact]
        public void MissingOrUnknownFieldsRemainUnchanged()
        {
            Assert.Equal("角色等級. 7. UNKNOWN. (+500)", Format("角色等級", "7", "UNKNOWN", "(+500)"));
            Assert.Equal("角色等級. 7. 1300", Format("角色等級", "7", "1300"));
            Assert.Equal("分數. 7. 1300. (+500)", Format("分數", "7", "1300", "(+500)"));
        }
        [Fact]
        public void EnglishHeadingUsesSuppliedLocaleFormats()
            => Assert.Equal("Level 7. Current XP 1300. Gained XP 500", ResultPagePolicy.Compose(
                ResultExperienceLabels.Apply(new[] { "Character Level", "7", "1300", "(+500)" },
                    "Level {0}", "Current XP {0}", "Gained XP {0}")));
    }
}
