using Xunit;
namespace DuelLinksAccess.Tests
{
    public sealed class StyleMissionPolicyTests
    {
        [Theory]
        [InlineData("ScenarioUIDuelAuto", "YgomButton", "Button", true, true, true, true, 1, true)]
        [InlineData("Single", "YgomButton", "Button", true, true, true, true, 1, false)]
        [InlineData("ScenarioUIDuelAuto", "YgomButton", "Button", false, true, true, true, 1, false)]
        [InlineData("ScenarioUIDuelAuto", "YgomButton", "Button", true, true, true, true, 2, false)]
        [InlineData("ScenarioUIDuelAuto", "YgomButton", "Other", true, true, true, true, 1, false)]
        [InlineData("ScenarioUIDuelAuto", "YgomButton", "Button", true, true, false, true, 1, false)]
        public void EntranceRequiresObservedShape(string screen, string name, string text,
            bool child, bool duel, bool auto, bool deck, int candidates, bool expected)
            => Assert.Equal(expected, StyleMissionPolicy.IsEntrance(screen, name, text, child, duel, auto, deck, candidates));

        [Theory]
        [InlineData("Single.Mission.AnotherMissionDialog.cwork.list.0.mlist.16", true)]
        [InlineData("Single.Mission.AnotherMissionDialog.cwork.list.0", false)]
        [InlineData("Single.Mission.AnotherMissionDialog.cwork.list.0.mlist.16.item", false)]
        [InlineData("Response.data.box.list.0", false)]
        public void RowBindingRequiresExactPath(string path, bool expected)
            => Assert.Equal(expected, StyleMissionPolicy.IsRowPath(path));

        [Fact]
        public void UnknownProgressIsNotInvented()
        {
            Assert.Equal("贏得10次決鬥", StyleMissionPolicy.Format("贏得10次決鬥。", ""));
            Assert.Equal("贏得10次決鬥", StyleMissionPolicy.Format("贏得10次決鬥。", "×2"));
            Assert.Null(StyleMissionPolicy.Format("", "(7/10)"));
        }

        [Fact]
        public void FormatUsesNativeProgress()
            => Assert.Equal(Loc.Get("style_mission_progress", "贏得10次決鬥", "7", "10"),
                StyleMissionPolicy.Format("贏得10次決鬥。", "(7/10)"));
    }
}
