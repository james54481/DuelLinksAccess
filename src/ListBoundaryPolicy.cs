namespace DuelLinksAccess
{
    internal static class ListBoundaryPolicy
    {
        internal static int Destination(int count, bool end, bool modified = false, bool editing = false)
            => count <= 0 || modified || editing ? -1 : end ? count - 1 : 0;
    }
}
