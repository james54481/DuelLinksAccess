using System;
using System.Diagnostics;
using UnityEngine;
using Il2CppYgomGame.Store;
using MelonLoader;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private void ApplyCrystalStoreWebLink(GameObject root)
        {
            if (root == null || root.name != "Store") return;
            int scrollbars = _items.RemoveAll(item => item.Go != null
                && StoreLabelPolicy.IsScrollbar(root.name, item.Go.name,
                    item.Go.GetComponentInParent<UnityEngine.UI.Scrollbar>() != null));
            if (scrollbars > 0) MelonLogger.Msg("[StoreWeb] Omitted native scrollbars=" + scrollbars);
            // The real Store page has a return arrow and the user opened the
            // single unnamed Link Button to verify its Legal/Privacy dialog.
            foreach (var item in _items)
                if (item.Go != null && item.Type == ItemType.Button
                    && StoreLabelPolicy.IsBack(root.name, item.Go.name, item.Label))
                    item.Label = Loc.Get("screen_back");
            var giftInfo = _items.FindAll(item => item.Go != null && item.Type == ItemType.Button
                && StoreGiftPolicy.EntryKey(root.name, item.Go.name, item.Label) != null);
            if (giftInfo.Count == 1)
            {
                giftInfo[0].Label = Loc.Get("store_monthly_gift_details");
                MelonLogger.Msg("[StoreGift] Bound native monthly information button.");
            }
            var links = _items.FindAll(item => item.Go != null && item.Type == ItemType.Button
                && StoreLabelPolicy.IsLegalLink(root.name, item.Go.name, item.Label));
            if (links.Count == 1)
            {
                links[0].Label = Loc.Get("store_legal_privacy");
                MelonLogger.Msg("[StoreWeb] Bound verified legal/privacy link.");
                int removed = _items.RemoveAll(item => item.Go != null && item.Type == ItemType.Button
                    && StoreLabelPolicy.IsRedundantTerm(root.name, item.Go.name, item.Label, true));
                MelonLogger.Msg("[StoreWeb] Omitted duplicate terms entrances=" + removed);
            }
            try
            {
                var store = root.GetComponent<StoreViewController>();
                if (store == null) store = root.GetComponentInChildren<StoreViewController>(false);
                if (store == null || !store.gameObject.activeInHierarchy) return;
                var banner = store.bannerRoot;
                if (banner == null || !banner.activeInHierarchy) return;
                string Caption() => (store.bannerCaption != null ? store.bannerCaption.text : "")
                    + " " + AccessibleUiText.Read(banner);
                var destination = DuelistPointLinkPolicy.StorePublicLanding(store.bannerUrl, Loc.Locale, Caption());
                // Log only the host and no raw URL, query, identifiers, or session values.
                var host = Uri.TryCreate(store.bannerUrl, UriKind.Absolute, out var uri) ? uri.Host : "(none)";
                MelonLogger.Msg("[StoreWeb] visible native banner host=" + host
                    + " externalCaption=" + DuelistPointLinkPolicy.IsExternalCaption(Caption()) + " officialPoint=" + (destination != null));
                if (destination == null) return;
                _items.RemoveAll(item => item.Go != null &&
                    (item.Go == banner || item.Go == store.bannerCaption?.gameObject ||
                    (item.Go.transform.IsChildOf(banner.transform)
                        && DuelistPointLinkPolicy.IsExternalCaption(item.Label))));
                _items.Insert(0, new ScreenItem {
                    Go = banner, Label = Loc.Get("store_duelist_point_web"), Type = ItemType.Button,
                    NativeAction = () => {
                        try
                        {
                            if (_screenRoot != root || !root.activeInHierarchy || !banner.activeInHierarchy
                                || store.bannerRoot != banner ||
                                DuelistPointLinkPolicy.StorePublicLanding(store.bannerUrl, Loc.Locale, Caption()) != destination)
                            { ScreenReader.Say(Loc.Get("ui_action_unavailable")); return; }
                            using var process = Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
                            ScreenReader.Say(Loc.Get("store_duelist_point_browser_opened"));
                            MelonLogger.Msg("[StoreWeb] Opened verified public DUELIST POINT landing in default browser.");
                        }
                        catch (Exception ex)
                        {
                            MelonLogger.Msg("[StoreWeb] Browser launch failed: " + ex.GetType().Name);
                            ScreenReader.Say(Loc.Get("screen_click_error"));
                        }
                    }
                });
            }
            catch (Exception ex) { MelonLogger.Msg("[StoreWeb] Banner read failed: " + ex.GetType().Name); }
        }
    }
}