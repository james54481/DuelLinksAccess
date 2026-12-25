using Xunit;
namespace DuelLinksAccess.Tests
{
    public class DominationMapListTests
    {
        [Theory]
        [InlineData("RouletteSelect", true)]
        [InlineData("DominationTopPage", false)]
        [InlineData("Album", false)]
        public void ScopeIsTheMapChooser(string page, bool expected)
            => Assert.Equal(expected, DominationMapPolicy.MapListPage(page));
        [Theory]
        [InlineData("0", 0)]
        [InlineData("3", 3)]
        [InlineData("", -1)]
        [InlineData("1.reward", -1)]
        [InlineData("-1", -1)]
        public void ReadMapIndexFromTheActualRow(string suffix, int expected)
        {
            string path = DominationMapPolicy.MapListAreaPrefix + suffix;
            Assert.Equal(expected, DominationMapPolicy.MapListIndex(path, path));
            Assert.Equal(-1, DominationMapPolicy.MapListIndex(path, path + ".other"));
        }
        [Fact]
        public void ImageStateDistinguishesMapCardsFromOtherPanelArt()
        {
            Assert.True(DominationMapPolicy.LockedMapCard("GUI_T_AreaBtnLock"));
            Assert.False(DominationMapPolicy.LockedMapCard("GUI_T_AreaBtnLockInfo"));
            Assert.True(DominationMapPolicy.OpenMapCard("GUI_T_AreaBtn01"));
            Assert.False(DominationMapPolicy.OpenMapCard("GUI_T_Area01"));
            Assert.False(DominationMapPolicy.OpenMapCard("GUI_T_AreaBtnLock"));
        }
        [Theory]
        [InlineData("4/21", "4/21")]
        [InlineData("4/4", "4/4")]
        [InlineData("日期12/18 13:00", null)]
        [InlineData("", null)]
        public void ReadNativeCompletionFraction(string input, string expected)
            => Assert.Equal(expected, DominationMapPolicy.MapListProgress(input));
        [Theory]
        [InlineData("地圖2完成，12/15 0:00 解鎖", true)]
        [InlineData("尚未開放", true)]
        [InlineData("Locked", true)]
        [InlineData("Unlocks 12/15", true)]
        [InlineData("已解鎖", false)]
        [InlineData("Unlocked", false)]
        [InlineData("地圖1", false)]
        public void LockUsesTheNativeStatement(string text, bool expected)
            => Assert.Equal(expected, DominationMapPolicy.OpensLater(text));
        [Theory]
        [InlineData("Map 1", true)]
        [InlineData("地圖2", true)]
        [InlineData("地圖2完成，12/15 0:00 解鎖", false)]
        public void AConditionIsNotTheMapTitle(string text, bool expected)
            => Assert.Equal(expected, DominationMapPolicy.MapListNumber(text));
        [Theory]
        [InlineData("ItemA0308", true)]
        [InlineData("ItemA0135", true)]
        [InlineData("GUI_T_Gacha_Bg001", false)]
        public void ExistingAndDominationCoinIconsAreAccepted(string sprite, bool expected)
            => Assert.Equal(expected, EventGachaPolicy.IsBalanceSprite(sprite));
    }
}