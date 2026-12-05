namespace DuelLinksAccess
{
    public enum TutorialArrowShape
    {
        // No specific target or handlers. Safe delayed cutscene advance.
        ClickToContinue,
        // A UI target or handler that requires user-driven activation.
        UISelectablePointer,
        // A 3D target rendered by a non-main camera.
        WorldColliderPointer,
    }

    public static class TutorialArrowPolicy
    {
        public static bool IsWithinViewport(float x, float y, int width, int height)
            => x >= 0 && x < width && y >= 0 && y < height;

        internal static bool CanRecoverDuelUi(bool tutorial, bool arrowEnabled, bool swipe,
            bool worldOrDisplayTarget, bool activeUiTarget)
            => tutorial && arrowEnabled && !swipe && !worldOrDisplayTarget && activeUiTarget;

        internal static bool ShouldSendRecoveredUi(bool registered, bool exactOrChildHit, bool accepted)
            => registered && exactOrChildHit && accepted;

        public static TutorialArrowShape SafeDefault
            => TutorialArrowShape.UISelectablePointer;

        public static TutorialArrowShape Classify(
            bool hasTarget,
            bool hasIpclick,
            bool worldCamera,
            bool hasUiGraphic)
        {
            if (!hasTarget)
            {
                return hasIpclick
                    ? TutorialArrowShape.UISelectablePointer
                    : TutorialArrowShape.ClickToContinue;
            }

            return worldCamera && !hasUiGraphic
                ? TutorialArrowShape.WorldColliderPointer
                : TutorialArrowShape.UISelectablePointer;
        }
    }
}
