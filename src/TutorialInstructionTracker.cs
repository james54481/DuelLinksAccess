using System;

namespace DuelLinksAccess
{
    internal sealed class TutorialInstructionTracker
    {
        private string _lastText;
        private float _lastInstructionTime;

        public bool Observe(string visibleText, out string announcement, float now)
        {
            announcement = null;
            if (string.IsNullOrWhiteSpace(visibleText)) return false;
            var text = string.Join(" ", visibleText.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            if (string.Equals(_lastText, text, StringComparison.Ordinal)) return false;
            _lastText = text;
            _lastInstructionTime = now;
            announcement = text;
            return true;
        }

        public bool HasRecentInstruction(float now)
        {
            float elapsed = now - _lastInstructionTime;
            return _lastText != null && elapsed >= 0f && elapsed < 1f;
        }

        public void Reset() => _lastText = null;
    }
}
