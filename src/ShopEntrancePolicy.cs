using System;

namespace DuelLinksAccess;

internal static class ShopEntrancePolicy
{
    internal const string FooterPath = "Layer4/SingleFooter/AreaButtons/Shop/YgomButton";

    internal static bool HideBuilding(string verifiedOperableFooterPath, bool clearOfTutorial)
        => clearOfTutorial && string.Equals(verifiedOperableFooterPath, FooterPath, StringComparison.Ordinal);
}