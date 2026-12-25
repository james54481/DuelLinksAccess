using System;

namespace DuelLinksAccess
{
    internal static class DominationResultPolicy
    {
        internal static bool Result(string page) => page == "ResultBasePage";
        internal static bool Map(string page) => page == "DominationTopPage";
        internal static bool Reward(string page) => page == "boxOpenEffect";
        internal static bool AfterResult(string page, float seconds)
            => Map(page) && seconds >= 0f && seconds <= 4f;
        internal static bool AfterCapture(string page, float seconds)
            => Reward(page) && seconds >= 0f && seconds <= 6f;
        internal static bool IsNext(string label)
            => label == "下一個" || string.Equals(label, "Next", StringComparison.OrdinalIgnoreCase);
        internal static bool Capturable(bool trackedMap, bool hasDialog, bool activeCover, bool coverOwnsCenter)
            => trackedMap && !hasDialog && activeCover && coverOwnsCenter;
    }
}
