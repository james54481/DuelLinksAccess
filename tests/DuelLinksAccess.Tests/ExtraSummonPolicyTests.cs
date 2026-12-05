using Xunit;
namespace DuelLinksAccess.Tests;

public sealed class ExtraSummonPolicyTests
{
    [Theory]
    [InlineData(true, 2, 4u, true, false, true)]
    [InlineData(false, 2, 4u, true, false, false)]
    [InlineData(true, 0, 4u, true, false, false)]
    [InlineData(true, 2, 0u, true, false, false)]
    [InlineData(true, 2, 8u, true, false, false)]
    [InlineData(true, 2, 12u, true, false, false)]
    [InlineData(true, 2, 4u, false, false, false)]
    [InlineData(true, 2, 4u, true, true, false)]
    public void TutorialPileUsesExactNativePermissionAndBoundLocalMenu(
        bool local, int uid, uint mask, bool bound, bool conflicting, bool expected)
        => Assert.Equal(expected, ExtraSummonPolicy.CanOpenTutorialPile(local, uid, mask, bound, conflicting));

    [Theory]
    [InlineData(true, false, false, 1, true)]
    [InlineData(false, true, true, 1, true)]
    [InlineData(false, true, false, 1, false)]
    [InlineData(false, false, true, 1, false)]
    [InlineData(false, true, true, 2, false)]
    [InlineData(true, false, false, 0, false)]
    public void TutorialPickerRequiresVerifiedRouteAndSingleMonster(
        bool normal, bool tutorial, bool verified, int max, bool expected)
        => Assert.Equal(expected, ExtraSummonPolicy.IsMonsterPicker(normal, tutorial, verified, max));

    [Fact]
    public void ChoosesIdentityInNativeSortedListInsteadOfOriginalExtraDeckOrdinal()
        => Assert.Equal(1, ExtraSummonPolicy.FindVisual(74, new[] {72,74}, new[] {1,0}, new[] {74,72}));

    [Fact]
    public void RefusesDifferentCardAtRecycledVisualIndex()
        => Assert.Equal(-1, ExtraSummonPolicy.FindVisual(74, new[] {74}, new[] {1}, new[] {74,72}));

    [Fact]
    public void MissingWantedCardNeverDefaultsToFirstLegalMonster()
        => Assert.Equal(-1, ExtraSummonPolicy.FindVisual(74, new[] {72}, new[] {0}, new[] {72}));

    [Fact]
    public void InvalidPooledEntriesDoNotOverrideLiveSelection()
        => Assert.Equal(1, ExtraSummonPolicy.FindVisual(74, new[] {74,74,72}, new[] {-1,0,24}, new[] {74,72}));

    [Fact]
    public void UnknownIdentityAndUnpopulatedListAreRejected()
    {
        Assert.Equal(-1, ExtraSummonPolicy.FindVisual(0, new[] {0}, new[] {0}, new[] {0}));
        Assert.Equal(-1, ExtraSummonPolicy.FindVisual(74, null, new[] {0}, new[] {74}));
        Assert.Equal(-1, ExtraSummonPolicy.FindVisual(74, new[] {74}, new[] {0}, null));
    }

    [Fact]
    public void ExtraEntryRequestsNativeListInsteadOfSendingCardOrdinal()
    {
        string source = File.ReadAllText(Path.Combine(LocalizationCatalogTests.FindRepositoryRoot(), "src", "DuelFieldNavigator.cs"));
        int start = source.IndexOf("private void SummonReadExtraCard(", StringComparison.Ordinal);
        int end = source.IndexOf("private void OpenActions(", start, StringComparison.Ordinal);
        string path = source[start..end];
        Assert.Contains("worker.OnDoCardCommand(player, LocateExtra, ExtraSummonPolicy.PileEntryIndex,", path);
        Assert.DoesNotContain("worker.OnDoCardCommand(player, LocateExtra, commandIndex", path);
        Assert.DoesNotContain("worker.OnDoCardCommand(player, LocateExtra, browseSlot", path);
        Assert.DoesNotContain("worker.OnTapLocator(", path);
        Assert.Contains("MenuActType.MainPhase", path);
        Assert.Contains("awaiting user Enter", path);
    }
}
