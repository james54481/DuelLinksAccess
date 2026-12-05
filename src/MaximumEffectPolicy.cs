namespace DuelLinksAccess
{
    internal static class MaximumEffectPolicy
    {
        public static bool IsAvailable(int mask, int index, int count)
            => count >= 1 && count <= 3 && index >= 0 && index < count && (mask & (1 << index)) != 0;

        public static int Move(int mask, int count, int current, int direction)
        {
            if (count < 1 || count > 3 || (direction != -1 && direction != 1)) return -1;
            if (current < 0 || current >= count) current = direction > 0 ? count - 1 : 0;
            for (int step = 1; step <= count; step++)
            {
                int index = (current + direction * step + count) % count;
                if (IsAvailable(mask, index, count)) return index;
            }
            return -1;
        }

        public static bool CanConfirm(int mask, int count, int index, int requested, bool announced,
            bool enabled, bool pending, bool callbackReady)
            => IsAvailable(mask, index, count) && (requested < 0 || index == requested)
                && announced && enabled && !pending && callbackReady;
    }
}