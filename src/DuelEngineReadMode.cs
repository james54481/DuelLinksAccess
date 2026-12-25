namespace DuelLinksAccess
{
    internal sealed class DuelEngineReadMode
    {
        public bool IsHollow { get; private set; }

        // Once confirmed, a later empty hand is not a mode change.
        public bool Observe(bool serverInitializer, int? engineHand, int visualHand)
        {
            IsHollow |= serverInitializer || (engineHand == 0 && visualHand > 0);
            return IsHollow;
        }

        public void Reset() => IsHollow = false;

        public static bool UseVisualFace(int engineFace, bool hollow)
            => engineFace != 1 && (engineFace != 0 || hollow);
    }
}
