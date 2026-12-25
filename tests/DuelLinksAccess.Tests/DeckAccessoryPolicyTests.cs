using Xunit;
namespace DuelLinksAccess.Tests
{
    public sealed class DeckAccessoryPolicyTests
    {
        [Theory]
        [InlineData("Customize", "Sleeve", true)]
        [InlineData("Customize", "Mat", true)]
        [InlineData("Customize", "Emblem", false)]
        [InlineData("Shop", "Sleeve", false)]
        public void PickerScope(string screen, string mode, bool expected)
            => Assert.Equal(expected, DeckAccessoryPolicy.Picker(screen, mode));

        [Theory]
        [InlineData(false, true, false, true, false)]
        [InlineData(true, false, true, false, false)]
        [InlineData(true, true, false, false, false)]
        [InlineData(true, true, true, false, true)]
        [InlineData(true, true, false, true, true)]
        public void TabRequiresNativeSelectionAndNewResults(bool changed, bool selected, bool empty,
            bool rows, bool expected)
            => Assert.Equal(expected, DeckAccessoryPolicy.TabReady(changed, selected, empty, rows));

        [Fact]
        public void CompleteNativeListKeepsOrderAndRemovesPadding()
            => Assert.Equal(new[] { "4000", "4053", "4551" },
                DeckAccessoryPolicy.Catalog(new[] { "4000", "", "4053", "4551", "4053" }, new[] { "4053" }));

        [Fact]
        public void UnrelatedOrUnobservedCatalogDoesNotReplaceNativeGrid()
        {
            Assert.Empty(DeckAccessoryPolicy.Catalog(new[] { "4053" }, new[] { "4551" }));
            Assert.Empty(DeckAccessoryPolicy.Catalog(new[] { "4000" }, new string[0]));
        }

        [Fact]
        public void SelectedMarkerOverridesUnrelatedCarouselPage()
            => Assert.Equal(3, DeckAccessoryPolicy.MarkedIndex(8, new[] { 3 }, 0, 0));

        [Fact]
        public void AmbiguousMarkersAndMismatchedPageAreNotDefaulted()
        {
            Assert.Equal(-1, DeckAccessoryPolicy.MarkedIndex(8, new[] { 3, 4 }, 0, 0));
            Assert.Equal(-1, DeckAccessoryPolicy.MarkedIndex(8, new int[0], 3, 0));
            Assert.Equal(-1, DeckAccessoryPolicy.MarkedIndex(8, new int[0], -1, -1));
            Assert.Equal(3, DeckAccessoryPolicy.MarkedIndex(8, new int[0], 3, 3));
            Assert.Equal(0, DeckAccessoryPolicy.MarkedIndex(8, new[] { 0 }, 1, 1));
        }

        [Theory]
        [InlineData(3, 1, true, 1, true, false)]
        [InlineData(3, 3, true, 3, false, false)]
        [InlineData(3, 1, false, 3, false, false)]
        [InlineData(3, -1, true, -1, false, false)]
        [InlineData(-1, 1, true, 1, false, true)]
        public void PendingAndSavedAreDistinct(int saved, int preview, bool dirty,
            int expected, bool pending, bool previewOnly)
        {
            Assert.Equal(expected, DeckAccessoryPolicy.ChooseReportedIndex(8, saved, preview, dirty, out bool p, out bool o));
            Assert.Equal(pending, p);
            Assert.Equal(previewOnly, o);
        }

        [Fact]
        public void CurrentLabelDoesNotRepeatItsCategory()
        {
            var decorated = Loc.Get("accessory_sleeve", "Default");
            Assert.Equal("Default", DeckAccessoryPolicy.WithoutCategory(decorated, true));
            Assert.Equal("迷宮兄弟", DeckAccessoryPolicy.WithoutCategory("迷宮兄弟", true));
        }

        [Fact]
        public void RejectsPlaceholderNames()
        {
            Assert.True(DeckAccessoryPolicy.NameUsable("卡套：迷宮兄弟", "4053"));
            Assert.False(DeckAccessoryPolicy.NameUsable("沒有對應的卡套", "4053"));
            Assert.False(DeckAccessoryPolicy.NameUsable("4053", "4053"));
        }
    }
}
