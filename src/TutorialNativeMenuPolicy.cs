namespace DuelLinksAccess
{
    internal static class TutorialNativeMenuPolicy
    {
        internal static bool IsField(int position) => position == 1 || position == 2 || position == 3
            || position == 5 || position == 6 || (position >= 8 && position <= 12);
        internal static bool IsSupportedMask(uint mask) => mask == 4 || mask == 8;
        internal static bool CanOpen(bool local, int position, int index, int uid, int cardId,
            uint mask, bool callbacksBound)
            => local && IsField(position) && index == 0 && uid > 0 && cardId > 0
                && IsSupportedMask(mask) && callbacksBound;
        internal static bool IsMaximumContinuation(int priorUid, int currentUid,
            bool local, int position, int index, uint mask)
            => priorUid > 0 && priorUid == currentUid && local && IsField(position)
                && index == 0 && mask == 8;

        internal static bool MatchesArrow(bool continuation, bool sameArrow, bool ownCommandArrow)
            => continuation ? sameArrow || ownCommandArrow : sameArrow && ownCommandArrow;

        internal static bool StillCurrent(int expectedUid, int currentUid, uint allowed, uint expectedMask,
            bool sameArrow, bool sameSelection)
            => expectedUid > 0 && expectedUid == currentUid && IsSupportedMask(expectedMask)
                && allowed == expectedMask && sameArrow && sameSelection;
    }
}
