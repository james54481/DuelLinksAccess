namespace DuelLinksAccess;
internal enum PackListMode { Unknown, Remaining, Owned }
internal static class PackListPolicy
{
    internal static PackListMode Mode(bool remaining, bool owned)
        => remaining == owned ? PackListMode.Unknown : remaining ? PackListMode.Remaining : PackListMode.Owned;

    internal static int? Count(PackListMode mode, int remain, int owned)
    {
        int count = mode == PackListMode.Remaining ? remain
            : mode == PackListMode.Owned ? owned : -1;
        return count >= 0 ? count : null;
    }
}