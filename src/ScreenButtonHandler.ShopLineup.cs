using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private sealed class ShopTab
        {
            public string Group, Name;
            public ButtonWidget Widget;
            public GameObject Go => Widget?.button?.gameObject;
            public bool Selected => Widget?.button != null && !Widget.button.interactable;
        }
        private List<ShopTab> _shopTabs = new();
        private string _shopGroup, _shopTabFocus, _shopRestoreKey;
        private GameObject _shopRoot, _shopRestoreGo;
        private int _shopWidgetCount;
        private GameObject _shopArchiveMarker;
        private const string ShopFavoriteFocus = "native:shop-favorite-filter";
        private readonly List<Il2CppYgomGame.Htjson.CardWidget> _shopDeferredCards = new();
        private float _shopPollAt;
        private const string ShopNativeSearchFocus = "native:shop-text-search";
        private static readonly string[] BoxNameFields = {
            "pack_name", "packName", "box_name", "boxName", "product_name", "name", "title"
        };
        // The product record and card-pack dictionaries are native ClientWork,
        // not endpoints. Read only exact IDs and candidate display-name fields.
        private static readonly string[] BoxNameRoots = {
            "Shop.product_list.products.list.", "Shop.product_list.products.",
            "Shop.commodity2.CardPacks."
        };

        private bool HandleShopLineupSearch()
        {
            if (_screenRoot == null || _screenRoot.name != "ShopLineup"
                || _shopRoot != _screenRoot || !_scanned || _textMode
                || !InputManager.TryConsumeKeyDown(KeyCode.M)) return false;

            var matches = _items.Select((item, i) => (item, i)).Where(x =>
                x.item.ShopFocusKey == ShopNativeSearchFocus && LabelExtractor.IsAlive(x.item.Go)
                && x.item.Go.activeInHierarchy).ToArray();
            if (matches.Length != 1)
            {
                ScreenReader.Say(Loc.Get("shop_lineup_search_unavailable"));
                return true;
            }

            _focusIndex = matches[0].i;
            ActivateCurrentItem();
            return true;
        }

        private static string ShopGroupOf(GameObject go, GameObject root)
        {
            for (var current = go?.transform; current != null; current = current.parent)
            {
                var data = current.GetComponent<HtjsonNode>()?.replaceParam;
                if (data != null)
                {
                    foreach (string key in new[] { "%grouppath%", "%datapath%", "%sublooppath%" })
                        if (data.TryGetValue(key, out var value))
                        {
                            string group = ShopLineupPolicy.Group(value?.ToString());
                            if (group != null) return group;
                        }
                }
                if (current.gameObject == root) break;
            }
            return null;
        }

        private List<ShopTab> ReadShopTabs(GameObject root)
        {
            var groups = ClientWork.getDictionaryByJsonPath("Shop.Lineup.data.group", null);
            var labels = new Dictionary<string, string>();
            if (groups == null) return new();
            foreach (var group in groups)
            {
                string key = group.Key;
                if (!ClientWork.getBoolByJsonPath("Shop.Lineup.data.group." + key + ".tab.enable", true)) continue;
                string label = ClientWork.getStringByJsonPath("Shop.Lineup.data.group." + key + ".tab.label", "");
                if (!string.IsNullOrWhiteSpace(label)) labels[key] = LabelExtractor.StripRichText(label).Trim();
            }
            var result = new List<ShopTab>();
            foreach (var widget in root.GetComponentsInChildren<ButtonWidget>(true))
            {
                if (widget == null || widget.button == null || !widget.button.gameObject.activeInHierarchy) continue;
                string label = LabelExtractor.StripRichText(widget.labelText?.text ?? widget.label ?? "").Trim();
                string key = ShopGroupOf(widget.gameObject, root);
                if (key == null || !labels.TryGetValue(key, out string expected) || label != expected) continue;
                if (result.Any(t => t.Group == key)) continue;
                result.Add(new ShopTab { Group = key, Name = expected, Widget = widget });
            }
            return result;
        }

        private string ShopTabLabel(ShopTab tab) => Loc.Get(tab.Selected
            ? "shop_lineup_tab_selected" : "shop_lineup_tab", tab.Name);

        private void ApplyShopLineup(GameObject root)
        {
            if (root == null || root.name != "ShopLineup") return;
            try
            {
                var tabs = ReadShopTabs(root);
                var selected = tabs.Where(t => t.Selected).ToArray();
                // The native archive is a separate ShopLineup with no tab bar.
                // Its Favorite control has the exact olddata binding even when filtered empty.
                var archive = tabs.Count == 0 ? _items.FirstOrDefault(item =>
                    item.Go != null && item.Go.name == "favoriteBtn"
                    && ShopGroupOf(item.Go, root) == ShopLineupPolicy.ArchivedGroup)?.Go : null;
                if (archive == null && (tabs.Count < 2 || selected.Length != 1))
                {
                    MelonLogger.Warning($"[ShopLineupAccess] Unverified tabs={tabs.Count} selected={selected.Length}; preserving original scan");
                    return;
                }
                string group = archive != null ? ShopLineupPolicy.ArchivedGroup : selected[0].Group;
                var tabObjects = tabs.Select(t => t.Go).ToArray();
                _items.RemoveAll(item => item.Go != null && (
                    item.Go.GetComponentInParent<Scrollbar>() != null
                    || tabObjects.Any(go => item.Go == go || item.Go.transform.IsChildOf(go.transform))
                    || !ShopLineupPolicy.KeepGroup(ShopGroupOf(item.Go, root), group, false)));
                var productRows = new HashSet<string>();
                var boxNames = new Dictionary<string, string>();
                var boxCatalogs = BoxNameRoots.Select(path =>
                    ClientWork.getDictionaryByJsonPath(path.TrimEnd('.'), null)).ToArray();
                _shopDeferredCards.Clear();
                int skippedPreviews = 0;
                foreach (var item in _items.ToArray())
                {
                    if (item.Go == null) continue;
                    // Use the existing scanner's actionable control, not a synthetic search.
                    // Require the exact label from the native card-box page.
                    if (item.Type == ItemType.Button && ShopSearchPolicy.IsNativeSearch(item.Label))
                    {
                        item.ShopFocusKey = ShopNativeSearchFocus;
                        continue;
                    }
                    if (item.Go.name == "favoriteBtn" && item.Label == "favorite")
                    {
                        item.Label = Loc.Get("shop_lineup_favorite_filter");
                        item.ShopFocusKey = ShopFavoriteFocus;
                        continue;
                    }
                    if (item.Go.name == "BackButton") { item.Label = Loc.Get("screen_back"); continue; }
                    item.Label = ShopLineupPolicy.Status(item.Label, Loc.Get("shop_lineup_sale"), Loc.Get("shop_lineup_new"));
                    string role = ShopProductRole(item.Go, root);
                    if (role == "shop_lineup_card")
                    {
                        var card = item.Go.GetComponent<Il2CppYgomGame.Htjson.CardWidget>();
                        string path = ShopProductPath(item.Go, root);
                        string link = path == null ? null : ClientWork.getStringByJsonPath(path + ".link", "");
                        item.ShopFocusKey = path == null ? null : "card:" + path;
                        if (path != null && ShopLineupPolicy.IsProductView(link) && productRows.Add(path))
                        {
                            var target = item.Go;
                            string expectedLink = link;
                            _items.Insert(_items.IndexOf(item), new ScreenItem { Go = target, ShopFocusKey = "open:" + path,
                                Label = Loc.Get("shop_lineup_open", ShopLineupPolicy.AddBoxName(item.Label,
                                    ReadShopBoxName(path, link, boxNames, boxCatalogs))), Type = ItemType.Button,
                                NativeAction = () => {
                                    if (_screenRoot != root || !LabelExtractor.IsAlive(target) || !target.activeInHierarchy
                                        || ClientWork.getStringByJsonPath(path + ".link", "") != expectedLink) return;
                                    Il2CppYgomSystem.Utility.UrlScheme.Open(expectedLink, null, null, target);
                                    MelonLogger.Msg("[ShopProduct] Requested native product view");
                                } });
                        }
                        bool hasCard = TryShopLineupCardId(card, out _);
                        // The same template is used for several box thumbnails.
                        // If this row already has its own product entry and there is
                        // no confirmed card identity, do not add an Unknown Card stop.
                        if (ShopLineupPolicy.SuppressUnidentifiedPreview(path != null && productRows.Contains(path), hasCard))
                        {
                            _items.Remove(item);
                            ++skippedPreviews;
                            if (card != null) _shopDeferredCards.Add(card);
                            continue;
                        }
                        if (hasCard)
                        {
                            Func<string> label = () => ShopLineupCardLabel(card);
                            item.Label = label(); item.LiveLabel = label;
                            item.NativeAction = () => {
                                if (_screenRoot == root && LabelExtractor.IsAlive(card.gameObject)
                                    && card.gameObject.activeInHierarchy && TryShopLineupCardId(card, out _))
                                    card.OnButton();
                            };
                        }
                        // Without an independent product entry, keep the original
                        // control and label instead of inventing a duplicate action.
                    }
                    else if (role != null)
                    {
                        string infoPath = ShopProductPath(item.Go, root);
                        string link = infoPath == null ? null : ClientWork.getStringByJsonPath(infoPath + ".link", "");
                        item.Label = Loc.Get(role, ShopLineupPolicy.AddBoxName(item.Label,
                            ReadShopBoxName(infoPath, link, boxNames, boxCatalogs)));
                        item.ShopFocusKey = infoPath == null ? null : "info:" + infoPath;
                    }
                }
                AddShopSupplementRows(root, group, boxNames, boxCatalogs);
                var entries = new List<ScreenItem>();
                foreach (var tab in tabs)
                {
                    var captured = tab;
                    entries.Add(new ScreenItem { Go = tab.Go, Label = ShopTabLabel(tab),
                        LiveLabel = () => ShopTabLabel(captured), Type = ItemType.Button,
                        NativeAction = () => ActivateShopTab(captured) });
                }
                _items.InsertRange(0, entries);
                _shopTabs = tabs; _shopGroup = group; _shopRoot = root; _shopArchiveMarker = archive;
                _shopWidgetCount = root.GetComponentsInChildren<ButtonWidget>(true).Length;
                MelonLogger.Msg($"[ShopLineupAccess] group={group} tabs={tabs.Count} items={_items.Count} unidentifiedPreviewsSkipped={skippedPreviews} boxNames={boxNames.Count(p => p.Value != null)}/{boxNames.Count}");
            }
            catch (Exception ex) { MelonLogger.Warning($"[ShopLineupAccess] {ex.Message}"); }
        }

        private static string ReadShopBoxName(string row, string link, Dictionary<string, string> cache,
            Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>[] catalogs)
        {
            string packId = ShopLineupPolicy.BoxPackId(link);
            if (packId == null || string.IsNullOrWhiteSpace(row)) return null;
            if (cache.TryGetValue(packId, out string cached)) return cached;

            string name = null;
            try
            {
                var record = ClientWork.getDictionaryByJsonPath(row, null);
                name = ReadBoxNameFields(record);
                if (name == null)
                    foreach (var catalog in catalogs)
                    {
                        if (catalog == null || !catalog.TryGetValue(packId, out var entry) || entry == null)
                            continue;
                        name = ReadBoxNameFields(entry.TryCast<Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>>());
                        if (name != null) break;
                    }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "ShopLineup", $"Box name scan {packId}: {ex.GetType().Name}");
            }
            name ??= ShopLineupPolicy.ConfirmedBoxName(packId);
            cache[packId] = name;
            return name;
        }

        private static string ReadBoxNameFields(Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object> record)
        {
            if (record == null) return null;
            foreach (string field in BoxNameFields)
                if (record.TryGetValue(field, out var value) && value != null)
                {
                    string name = ShopLineupPolicy.ValidateBoxName(LabelExtractor.StripRichText(value.ToString()));
                    if (name != null) return name;
                }
            return null;
        }

        private static bool TryShopLineupCardId(Il2CppYgomGame.Htjson.CardWidget card, out int id)
        {
            id = 0;
            try
            {
                if (card == null || !card.loaded || card.iid == null || card.iid.GetCategory().ToString() != "CARD")
                    return false;
                id = card.iid.GetMrk();
                return id > 0;
            }
            catch { return false; }
        }

        private static string ShopLineupCardLabel(Il2CppYgomGame.Htjson.CardWidget card)
        {
            string name = TryShopLineupCardId(card, out int id) ? CardFormatter.GetName(id) : null;
            if (string.IsNullOrWhiteSpace(name) || name == Loc.Get("duel_unknown_card"))
                return Loc.Get("shop_lineup_card_unnamed");
            return Loc.Get("shop_lineup_card", name);
        }

        private static string ShopProductPath(GameObject go, GameObject root)
        {
            for (var current = go.transform; current != null; current = current.parent)
            {
                var data = current.GetComponent<HtjsonNode>()?.replaceParam;
                if (data != null)
                    foreach (string key in new[] { "%datapath%", "%sublooppath%" })
                        if (data.TryGetValue(key, out var value))
                        {
                            string path = value?.ToString();
                            if (ShopLineupPolicy.Group(path) != null
                                && ShopLineupPolicy.IsProductView(ClientWork.getStringByJsonPath(path + ".link", ""))) return path;
                        }
                if (current.gameObject == root) break;
            }
            return null;
        }

        private static string ShopProductRole(GameObject go, GameObject root)
        {
            if (go.name != "card" && go.name != "btn") return null;
            for (var current = go.transform; current != null; current = current.parent)
            {
                var data = current.GetComponent<HtjsonNode>()?.replaceParam;
                if (data != null)
                    foreach (string key in new[] { "%datapath%", "%sublooppath%" })
                    {
                        if (!data.TryGetValue(key, out var value)) continue;
                        string path = value?.ToString();
                        if (ShopLineupPolicy.Group(path) == null) continue;
                        bool link = !string.IsNullOrWhiteSpace(ClientWork.getStringByJsonPath(path + ".link", ""));
                        bool info = !string.IsNullOrWhiteSpace(ClientWork.getStringByJsonPath(path + ".footer.infolink", ""));
                        string role = ShopLineupPolicy.Role(go.name, link, info);
                        if (role != null) return role;
                    }
                if (current.gameObject == root) break;
            }
            return null;
        }

        private bool ShopArchiveIsActive() => LabelExtractor.IsAlive(_shopArchiveMarker)
            && _shopArchiveMarker.activeInHierarchy
            && ShopGroupOf(_shopArchiveMarker, _screenRoot) == ShopLineupPolicy.ArchivedGroup;

        private bool ShopLineupAllowsActivation(ScreenItem item)
        {
            if (_screenRoot == null || _screenRoot.name != "ShopLineup" || _shopRoot != _screenRoot) return true;
            try
            {
                var selected = _shopTabs.Where(t => LabelExtractor.IsAlive(t.Go) && t.Selected).ToArray();
                bool tab = _shopTabs.Any(t => t.Go == item.Go);
                bool activeGroup = _shopGroup == ShopLineupPolicy.ArchivedGroup
                    ? selected.Length == 0 && ShopArchiveIsActive()
                    : selected.Length == 1 && selected[0].Group == _shopGroup;
                if (!activeGroup || !ShopLineupPolicy.KeepGroup(ShopGroupOf(item.Go, _screenRoot), _shopGroup, tab))
                {
                    if (selected.Length == 1) _shopTabFocus = selected[0].Group;
                    _scanned = false; _scanDelay = 0.1f; _scanAttempts = 0;
                    ScreenReader.Say(Loc.Get("screen_rescan"));
                    return false;
                }
                // Search, sorting and filter controls may rebuild the same root
                // without changing its widget count. Refresh after the native action.
                if (!tab) { _shopRestoreGo = item.Go; _shopRestoreKey = item.ShopFocusKey; _tabRescanDelay = 0.4f; }
                return true;
            }
            catch
            {
                _scanned = false; _scanDelay = 0.1f; _scanAttempts = 0;
                return false;
            }
        }

        private void ActivateShopTab(ShopTab tab)
        {
            if (_screenRoot != _shopRoot || !LabelExtractor.IsAlive(tab.Go) || !tab.Go.activeInHierarchy) return;
            if (tab.Selected) { ScreenReader.Say(ShopTabLabel(tab)); return; }
            if (!tab.Widget.button.IsInteractable()) return;
            _shopTabFocus = tab.Group;
            var data = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(tab.Go, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(tab.Go, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(tab.Go, data, ExecuteEvents.pointerClickHandler);
            _tabRescanDelay = 0.25f;
        }

        private void PollShopLineup()
        {
            if (_screenRoot == null || _screenRoot.name != "ShopLineup" || !_scanned
                || _shopRoot != _screenRoot || Time.unscaledTime < _shopPollAt) return;
            _shopPollAt = Time.unscaledTime + 0.4f;
            try
            {
                var selected = _shopTabs.Where(t => LabelExtractor.IsAlive(t.Go) && t.Selected).ToArray();
                int count = _screenRoot.GetComponentsInChildren<ButtonWidget>(true).Length;
                bool archive = _shopGroup == ShopLineupPolicy.ArchivedGroup;
                if (!archive && selected.Length != 1) return;
                string group = archive
                    ? (ShopArchiveIsActive() ? ShopLineupPolicy.ArchivedGroup : null)
                    : selected[0].Group;
                // Restore a real featured card as soon as its native identity
                // has loaded, even if the widget count stayed the same.
                bool previewReady = _shopDeferredCards.Any(card => LabelExtractor.IsAlive(card?.gameObject)
                    && card.gameObject.activeInHierarchy && TryShopLineupCardId(card, out _));
                if (group == _shopGroup && count == _shopWidgetCount && !previewReady) return;
                if (group != _shopGroup) _shopTabFocus = group;
                else if (_focusIndex >= 0 && _focusIndex < _items.Count) { _shopRestoreGo = _items[_focusIndex].Go; _shopRestoreKey = _items[_focusIndex].ShopFocusKey; }
                _scanned = false; _scanDelay = 0.15f; _scanAttempts = 0;
            }
            catch { /* A replaced root will be handled by the normal screen scan. */ }
        }

        private bool RestoreShopLineupFocus()
        {
            if (_screenRoot == null || _screenRoot.name != "ShopLineup") return false;
            int index = _shopTabFocus == null ? -1 : _items.FindIndex(i =>
                _shopTabs.Any(t => t.Group == _shopTabFocus && t.Go == i.Go));
            if (index < 0 && _shopRestoreKey != null) index = _items.FindIndex(i => i.ShopFocusKey == _shopRestoreKey);
            if (index < 0 && _shopRestoreGo != null) index = _items.FindIndex(i => i.Go == _shopRestoreGo);
            bool returnedFromSearch = _shopRestoreKey == ShopNativeSearchFocus
                || _shopRestoreKey == ShopFavoriteFocus;
            _shopTabFocus = null; _shopRestoreGo = null; _shopRestoreKey = null;
            if (index < 0) return false;
            _focusIndex = index;
            if (returnedFromSearch)
            {
                var text = AccessibleUiText.ReadParts(_screenRoot).FirstOrDefault(ShopSearchPolicy.IsNativeEmptyResult);
                if (text != null) ScreenReader.Say(text);
                AnnounceCurrentItem(queued: text != null);
            }
            else AnnounceCurrentItem();
            return true;
        }
    }
}
