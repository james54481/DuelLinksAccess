namespace DuelLinksAccess
{
    public static class ExtraSummonPolicy
    {
        public const int PileEntryIndex = 0;
        // Duel tutorials also use an in-field instruction banner, without a
        // TutorialArrow view controller. The native work/mask is authoritative.
        public static bool CanOpenTutorialPile(bool localPlayer, int wantedUid,
            uint tutorialMask, bool callbacksBound, bool conflictingMenu)
            => localPlayer && wantedUid > 0 && tutorialMask == 4
                && callbacksBound && !conflictingMenu;
        public static bool IsMonsterPicker(bool normalList, bool tutorialList,
            bool verifiedTutorialRoute, int maximumSelections)
            => maximumSelections == 1 && (normalList || (verifiedTutorialRoute && tutorialList));
        public static int FindVisual(int wantedUid, int[] visualUids, int[] dataIndices, int[] itemUids)
        {
            if (wantedUid <= 0 || visualUids == null || dataIndices == null || itemUids == null) return -1;
            for (int i = 0; i < visualUids.Length && i < dataIndices.Length; i++)
            {
                int data = dataIndices[i];
                if (data >= 0 && data < itemUids.Length && visualUids[i] == wantedUid
                    && itemUids[data] == wantedUid) return i;
            }
            return -1;
        }
    }
}
