using Xunit;
namespace DuelLinksAccess.Tests;
public sealed class CardSelectionPolicyTests
{
    [Theory]
    [InlineData(0, 2, 3, 2)]
    [InlineData(2, 0, 3, 0)]
    [InlineData(0, -1, 3, -1)]
    [InlineData(0, 3, 3, -1)]
    [InlineData(-1, 0, 3, -1)]
    public void SortedVisualsUseGameDataIndex(int visual, int mapped, int count, int expected)
        => Assert.Equal(expected, CardSelectionPolicy.ResolveDataIndex(visual, mapped, count));

    [Theory]
    [InlineData(0, 1, 2, false, false, false, -1, -1, null, "duel_face_down_monster")]
    [InlineData(1, 0, 8, false, false, false, -1, -1, null, "duel_face_down_spell_trap")]
    [InlineData(0, 1, 12, false, true, false, -1, -1, null, "duel_face_down_spell_trap")]
    [InlineData(0, 0, 2, false, false, false, 0, 2, false, null)]
    [InlineData(0, 0, 0, false, false, false, -1, -1, null, "duel_face_down_card")]
    [InlineData(0, 0, 0, false, true, false, -1, -1, null, null)]
    [InlineData(0, 0, 0, false, false, true, -1, -1, null, null)]
    [InlineData(0, -1, -1, null, null, false, 1, 3, false, "duel_face_down_monster")]
    [InlineData(0, 1, 2, true, true, false, 1, 2, true, null)]
    [InlineData(1, -1, -1, null, null, false, -1, -1, null, null)]
    public void HiddenStateIsIndependentOfCardIdentityAndNeverLabelsOwnCardAsUnknown(
        int me, int player, int position, bool? face, bool? visualFace, bool activation,
        int rootPlayer, int rootPosition, bool? rootFace, string expected)
        => Assert.Equal(expected, CardSelectionPolicy.HiddenLabelKey(me, player, position,
            face, visualFace, activation, rootPlayer, rootPosition, rootFace));

    [Theory]
    [InlineData(1, "duel_face_down_monster")]
    [InlineData(5, "duel_face_down_monster")]
    [InlineData(8, "duel_face_down_spell_trap")]
    [InlineData(10, "duel_face_down_spell_trap")]
    [InlineData(-1, "duel_face_down_card")]
    public void ZoneDeterminesOnlyPublicType(int locate, string expected)
        => Assert.Equal(expected, CardSelectionPolicy.FaceDownKey(locate));

    [Theory]
    [InlineData(11125, 11125, 70, 70, 3, true)]
    [InlineData(11125, 12451, 70, 70, 3, false)]
    [InlineData(11125, 11125, 70, 72, 3, false)]
    [InlineData(11125, 11125, 0, 0, 3, false)]
    [InlineData(11125, 11125, 70, 70, -1, false)]
    public void ExtraSummonRequiresSameLiveCard(int expected, int actual, int uid, int actualUid, int index, bool allowed)
        => Assert.Equal(allowed, CardSelectionPolicy.CanDispatchExtra(expected, actual, uid, actualUid, index));
    [Theory]
    [InlineData(true, 2, 2, 0, 41, 41, 41, 11158, 11158)]
    [InlineData(true, 2, 2, 41, 41, 41, 41, 11158, 11158)]
    [InlineData(false, 2, 2, 0, 41, 41, 41, 11158, 0)]
    [InlineData(true, 2, 1, 0, 41, 41, 41, 11158, 0)]
    [InlineData(true, 2, 2, 0, 41, 42, 41, 11158, 0)]
    [InlineData(true, 2, 2, 0, 41, 41, 42, 11158, 0)]
    [InlineData(true, 2, 2, 0, 41, 41, 0, 11158, 0)]
    [InlineData(true, 2, 2, 0, 0, 0, 0, 11158, 0)]
    [InlineData(true, 2, 2, 0, 41, 41, 41, 0, 0)]
    public void PublicSelectionTextureRequiresVisibleMatchingLiveRow(bool visible,
        int mappedIndex, int itemIndex, int itemUid, int mixed, int visualUid,
        int managedUid, int managedId, int expected)
        => Assert.Equal(expected, CardSelectionPolicy.VisibleSelectionCardId(visible,
            mappedIndex, itemIndex, itemUid, mixed, visualUid, managedUid, managedId));

    [Theory]
    [InlineData(0, 11158, 11158)]
    [InlineData(11158, 11158, 11158)]
    [InlineData(11158, 0, 11158)]
    [InlineData(11158, 6023, -1)]
    [InlineData(-1, 11158, -1)]
    public void ConflictingPublicTextureIdsNeverResolve(int previous, int candidate, int expected)
        => Assert.Equal(expected, CardSelectionPolicy.MergeVisibleSelectionCardId(previous, candidate));

}
