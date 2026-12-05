namespace DuelLinksAccess
{
    // A tutorial can return to its menu without emitting DuelEnd. Require a
    // verified content-stack snapshot and a stable known menu, never a dialog
    // classification or a momentarily missing controller alone.
    public sealed class DuelLifecycleTracker
    {
        private string _candidate;
        private float _since;
        private float _last;
        private bool _sawDuelContent;
        public void Pause() { _candidate = null; _since = _last = 0; }
        public void Reset() { Pause(); _sawDuelContent = false; }
        public static bool IsReturnPage(string name)
            => name == "Single" || name == "HtjsonPage" || name == "Title"
                || name == "Gate" || name == "CardCenterMainMenu";
        public bool Observe(bool inDuel, bool snapshotKnown, bool duelOnStack, string top, float now)
        {
            if (!inDuel) { Reset(); return false; }
            if (!snapshotKnown) { Pause(); return false; }
            if (duelOnStack) { _sawDuelContent = true; Pause(); return false; }
            if (!_sawDuelContent || !IsReturnPage(top)
                || float.IsNaN(now) || float.IsInfinity(now))
            { Pause(); return false; }
            if (_candidate != top || now < _last)
            { _candidate = top; _since = now; _last = now; return false; }
            _last = now;
            return now - _since >= 0.5f;
        }
    }
}
