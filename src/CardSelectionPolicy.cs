namespace DuelLinksAccess
{
    /// <summary>Never substitute a display ordinal for an unverified game index.</summary>
    public static class CardSelectionPolicy
    {
        public static int ResolveDataIndex(int visualIndex, int mappedIndex, int itemCount)
            => visualIndex >= 0 && mappedIndex >= 0 && mappedIndex < itemCount
                ? mappedIndex : -1;

        // Field type is public: use the native position, never the hidden card DB id.
        public static bool MonsterPosition(int position) => position is 1 or 2 or 3 or 5 or 6;
        public static bool SpellPosition(int position) => position is >= 8 and <= 12;
        public static bool FieldPosition(int position) => MonsterPosition(position) || SpellPosition(position);

        public static string FaceDownKey(int position) => MonsterPosition(position)
            ? "duel_face_down_monster" : SpellPosition(position)
                ? "duel_face_down_spell_trap" : "duel_face_down_card";

        // The mapped ListItem status describes the native field position. The
        // rendered ListCard's Face is independent of whether the card has a DB id.
        public static string HiddenLabelKey(int localPlayer, int nativePlayer, int nativePosition,
            bool? nativeFace, bool? listFace, bool localActivation, int rootPlayer,
            int rootPosition, bool? rootFace)
        {
            bool nativeField = FieldPosition(nativePosition) && nativePlayer is 0 or 1;
            bool rootField = FieldPosition(rootPosition) && rootPlayer is 0 or 1;
            bool localKnown = localPlayer is 0 or 1;
            bool nativeOpponent = nativeField && localKnown && nativePlayer != localPlayer;
            bool rootOpponent = rootField && localKnown && rootPlayer != localPlayer;
            if (nativeOpponent && nativeFace == false) return FaceDownKey(nativePosition);
            if (rootOpponent && rootFace == false) return FaceDownKey(rootPosition);
            // Do not downgrade an explicitly local card in the player's own
            // selection/activation list. A rendered back without an identity or
            // verified owner is still a back, never a guessed card name.
            if ((nativeField && localKnown && nativePlayer == localPlayer)
                || (rootField && localKnown && rootPlayer == localPlayer)) return null;
            if (listFace == false && (!localActivation || nativeOpponent || rootOpponent))
                return FaceDownKey(nativeOpponent ? nativePosition : rootOpponent ? rootPosition : -1);
            return null;
        }

        // A rendered, explicitly open selection row may carry the ID for its
        // displayed texture even when the duel engine's UID lookup is hollow.
        // Require the exact visual/data mapping and the same live UID.
        public static int VisibleSelectionCardId(bool visible, int mappedIndex, int itemIndex,
            int itemUid, int mixedId, int visualUid, int managedUid, int managedId)
        {
            if (!visible || mappedIndex < 0 || mappedIndex != itemIndex
                || visualUid <= 0 || visualUid != (itemUid > 0 ? itemUid : mixedId)
                || managedUid != visualUid || managedId <= 0 || managedId >= 100000)
                return 0;
            return managedId;
        }

        public static int MergeVisibleSelectionCardId(int previous, int candidate)
            => previous < 0 || (previous > 0 && candidate > 0 && previous != candidate)
                ? -1 : candidate > 0 ? candidate : previous;

        public static bool CanDispatchExtra(int expectedCardId, int actualCardId,
            int expectedUid, int actualUid, int commandIndex)
            => expectedCardId > 0 && expectedCardId == actualCardId
                && expectedUid > 0 && expectedUid == actualUid && commandIndex >= 0;
    }
}
