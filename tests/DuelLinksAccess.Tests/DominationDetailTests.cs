using Xunit;
namespace DuelLinksAccess.Tests
{
    public class DominationDetailTests
    {
        [Fact]
        public void SupportEntryDoesNotMislabelDuelists()
        {
            const string path = "Event.DuelDomination.data.top.area.1009.duelist.0";
            Assert.True(DominationDetailPolicy.SupportEntry(path, "艾希莉"));
            Assert.False(DominationDetailPolicy.SupportEntry(path, "帥氣史丹"));
            Assert.False(DominationDetailPolicy.SupportEntry(path.Replace("1009", "1013"), "艾希莉"));
            Assert.True(DominationDetailPolicy.SupportEntry(path.Replace("1009", "1017"), "龍可"));
            Assert.False(DominationDetailPolicy.SupportEntry(path.Replace("1009", "1013"), "龍可"));
        }

        [Theory]
        [InlineData(12, 12, 0.8f, true)]
        [InlineData(12, 13, 0.8f, false)]
        [InlineData(12, 12, 3.1f, false)]
        [InlineData(0, 0, 0f, false)]
        public void SupportObservationMustFollowTheSameMapAction(int source, int current, float age, bool expected)
            => Assert.Equal(expected, DominationDetailPolicy.SupportObservation(source, current, age));

        [Fact]
        public void SupportBodyRequiresNativeTitleAndDoesNotReadCloseTwice()
        {
            Assert.Equal("②：攻擊力上升200點",
                DominationDetailPolicy.SupportBody(new[] { "②：攻擊力上升200點。", "支援效果", "關閉" }));
            Assert.Null(DominationDetailPolicy.SupportBody(new[] { "獎勵", "關閉" }));
            Assert.Null(DominationDetailPolicy.SupportBody(new[] { "支援效果", "關閉" }));
        }

        [Theory]
        [InlineData("攻佔地圖獎勵", 0)]
        [InlineData("攻佔區域獎勵", 1)]
        [InlineData("樂透獎勵清單", -1)]
        public void NativeTabIdentity(string label, int id) => Assert.Equal(id, DominationDetailPolicy.Tab(label));
        [Fact]
        public void RewardPathMustBelongToTheSelectedTab()
        {
            string path = DominationDetailPolicy.Rewards + ".tab.1.list.0.items.0";
            Assert.True(DominationDetailPolicy.RewardRow(path, 1));
            Assert.False(DominationDetailPolicy.RewardRow(path, 0));
            Assert.False(DominationDetailPolicy.RewardRow(path + ".count", 1));
            Assert.Equal(DominationDetailPolicy.Rewards + ".tab.1.list.0", DominationDetailPolicy.RewardGroup(path));
        }
        [Fact]
        public void PreferRenderedQuantityAndIgnoreDecorativeMultipliers()
        {
            Assert.Equal("3,000", DominationDetailPolicy.Count(new[] { "金幣", "3,000", "×2" }, 2));
            Assert.Equal("1", DominationDetailPolicy.Count(new[] { "卡套", "×2" }, 1));
            Assert.Null(DominationDetailPolicy.Count(new[] { "卡套", "×2" }, -1));
        }
        [Fact]
        public void StoryPathAndHiddenTitleAreDifferentFromPlayback()
        {
            Assert.True(DominationDetailPolicy.StoryEntry("Album.data.slist.0.scenario.0.list.0"));
            Assert.False(DominationDetailPolicy.StoryEntry("Album.data.slist.0.scenario.0"));
            Assert.True(DominationDetailPolicy.MainStory("▼主劇情"));
            Assert.True(DominationDetailPolicy.Secret("？ ？ ？"));
            Assert.False(DominationDetailPolicy.Secret("開場"));
            Assert.Equal("開場", DominationDetailPolicy.RemovePlaybackPrefix("播放：播放：開場"));
            Assert.Equal("Intro", DominationDetailPolicy.RemovePlaybackPrefix("Play: Intro"));
            Assert.Equal("開場", DominationDetailPolicy.RemovePlaybackPrefix("開場"));
        }
    }
}