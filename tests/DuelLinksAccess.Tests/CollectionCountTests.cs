using System.Globalization;
using Xunit;
namespace DuelLinksAccess.Tests;

public sealed class CollectionCountTests
{
    [Theory]
    [InlineData(new int[] {4874, 11, 4874}, new int[] {12}, 4874, 2)]
    [InlineData(new int[] {11}, new int[] {4874, 4874}, 4874, 2)]
    [InlineData(new int[] {4874}, new int[] {4874}, 4874, 2)]
    [InlineData(new int[] {11}, new int[] {12}, 4874, 0)]
    [InlineData(new int[] {}, new int[] {}, 4874, 0)]
    public void DeckCopiesCountEveryMatchingCardInBothLiveZones(int[] main, int[] extra, int mrk, int expected)
        => Assert.Equal(expected, DeckEditPolicy.CountCardCopies(main, extra, mrk));

    [Theory]
    [InlineData("zh-TW", "持有 6 張。牌組中有 2 張。")]
    [InlineData("en", "Owned 6 copies. 2 copies in deck.")]
    public void OwnedCountPrecedesDeckCount(string locale, string expected)
    {
        var catalog = LocalizationCatalog.ReadCatalog(locale);
        string owned = string.Format(CultureInfo.InvariantCulture, catalog["deck_card_owned_count"], 6);
        string used = string.Format(CultureInfo.InvariantCulture, catalog["deck_card_in_deck"], 2);
        Assert.Equal(expected, string.Format(CultureInfo.InvariantCulture, catalog["deck_card_collection_counts"], owned, used));
    }

    [Fact]
    public void VerboseCollectionUsesOwnedInventoryAndRefreshesBothDecks()
    {
        string source = File.ReadAllText(Path.Combine(LocalizationCatalogTests.FindRepositoryRoot(), "src", "DeckEditHandler.cs"));
        string detail = source[source.IndexOf("private string FormatCardVerbose(")..source.IndexOf("private string GetCardName(")];
        Assert.Contains("if (_currentZone == Zone.Collection", detail);
        Assert.Contains("_vc.trunkData.GetNum(mrk)", detail);
        Assert.Contains("TryReadDeckCopies(mrk, out int inDeck)", detail);
        Assert.Contains("deck_card_owned_unknown", detail);
        Assert.Contains("deck_card_in_deck_unknown", detail);
        Assert.Contains("deck_card_collection_counts", detail);
        Assert.Contains("ownedText, deckText", detail);
        Assert.DoesNotContain("GetNumForDeck(mrk, 0)", source);
        Assert.Contains("!RefreshDeckLists()", source);
        Assert.Contains("CountCardCopies(_mainDeckMrks, _extraDeckMrks, mrk)", source);
    }
}