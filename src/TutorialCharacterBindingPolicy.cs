namespace DuelLinksAccess
{
    internal static class TutorialCharacterBindingPolicy
    {
        internal static int? CharacterId(string method, bool integerArgument, bool sameTarget, bool enabled, int value)
            => method == "OnCharaSelect" && integerArgument && sameTarget && enabled && value > 0 ? value : null;
    }
}
