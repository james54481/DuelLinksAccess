using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Menu;
using Il2CppYgomGame.Shop;

namespace DuelLinksAccess
{
    /// <summary>
    /// Keyboard-driven shop accessibility handler.
    /// Provides category navigation, item browsing with names and prices,
    /// currency balance reading, and purchase/detail activation.
    /// </summary>
    public partial class ShopHandler
    {
        #region Types

        private enum Category
        {
            Cards,
            Structure,
            Etc,
            Bundle,
            DPass,
            Accessories,
            HomeBg
        }

        #endregion

        #region Fields

        private ShopViewController2 _vc;
        private bool _wasActive;
        private string _lastVcGoName = "";

        private Category _currentCategory = Category.Cards;
        private int _focusIndex;
        private string _productQuery = "";
        private readonly List<PurchaseButton> _purchaseActions = new();
        private int _purchaseActionIndex;
        private bool _purchaseActionMode;
        private string _announcedPurchaseLabel;
        private MerchViewContentItem _purchaseOwner;
        private GameObject _purchaseRoot;
        private bool _purchaseUsesBoxView;

        // Cached item list for current category
        private readonly List<MerchViewContentItem> _currentItems = new();

        // Cooldown to prevent rapid-fire activation
        private float _operationCooldown;
        private const float OperationCooldownTime = 0.5f;

        // Delayed initial scan (shop content loads asynchronously)
        private float _initialScanDelay;
        private bool _initialScanDone;
        private int _initialScanAttempts;

        // Available categories (only those with active MerchViews)
        private readonly List<Category> _availableCategories = new();

        #endregion

        #region Properties

        /// <summary>
        /// Whether the handler is actively managing the shop screen.
        /// </summary>
        public bool IsActive { get; private set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Called each frame from Main.UpdateHandlers().
        /// </summary>
        public void Update()
        {
            if (_operationCooldown > 0f)
                _operationCooldown -= Time.deltaTime;

            if (GameStateTracker.CurrentScreen != GameScreen.Shop)
            {
                if (_wasActive) Deactivate();
                return;
            }

            var vc = TryGetShopVC();
            if (vc == null)
            {
                if (_wasActive) Deactivate();
                return;
            }

            string goName = vc.gameObject?.name ?? "";
            if (!_wasActive || vc != _vc || goName != _lastVcGoName)
            {
                Activate(vc, goName);
            }

            if (UpdateCosmeticShop()) return;
            // Wait for delayed initial scan
            if (!_initialScanDone)
            {
                _initialScanDelay -= Time.deltaTime;
                if (_initialScanDelay <= 0f)
                    DoInitialScan();
                return;
            }

            ProcessInput();
        }

        #endregion

        #region Lifecycle

        private void Activate(ShopViewController2 vc, string goName)
        {
            ResetCosmeticShop();
            _vc = vc;
            _lastVcGoName = goName;
            _wasActive = true;
            IsActive = true;
            _focusIndex = 0;
            _productQuery = "";
            _purchaseActionMode = false;
            _purchaseActions.Clear();
            _initialScanDone = false;
            _initialScanDelay = 1.0f;
            _initialScanAttempts = 0;

            DebugLogger.Log(LogCategory.Handler, "Shop",
                $"Activated, waiting for initial scan...");
        }

        private void DoInitialScan()
        {
            _initialScanAttempts++;

            RefreshAvailableCategories();

            DebugLogger.Log(LogCategory.Handler, "Shop",
                $"Scan attempt {_initialScanAttempts}: {_availableCategories.Count} categories");

            if (_availableCategories.Count == 0 && _initialScanAttempts < 8)
            {
                _initialScanDelay = 0.5f;
                return;
            }

            _initialScanDone = true;

            if (_availableCategories.Count > 0)
                _currentCategory = _availableCategories[0];

            RefreshCurrentItems();

            string balanceText = ReadAllBalances();
            string categoryName = GetCategoryName(_currentCategory);
            int itemCount = _currentItems.Count;

            if (_availableCategories.Count > 0)
            {
                string intro = Loc.Get("shop_entered", balanceText, categoryName, itemCount);
                // Product entry says the shortcut before item speech can interrupt it.
                ScreenReader.Say(itemCount > 0 ? Loc.Get("shop_purchase_entry_hint") + " " + intro : intro);
            }
            else
            {
                ScreenReader.Say(Loc.Get("shop_entered_empty", balanceText));
            }

            if (_currentItems.Count > 0)
                AnnounceCurrentItem(queued: true);
        }

        private void Deactivate()
        {
            _wasActive = false;
            IsActive = false;
            _vc = null;
            _currentItems.Clear();
            _availableCategories.Clear();
            ResetCosmeticShop();

            DebugLogger.Log(LogCategory.Handler, "Shop", "Deactivated");
        }

        #endregion

        #region VC Detection

        /// <summary>
        /// Attempts to find ShopViewController2 as the top content VC.
        /// </summary>
        private ShopViewController2 TryGetShopVC()
        {
            try
            {
                var namedMgr = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedMgr == null) return null;

                Il2CppYgomSystem.UI.ViewControllerManager contentMgr;
                if (!namedMgr.TryGetValue("content", out contentMgr) || contentMgr == null)
                    return null;

                var topVc = contentMgr.GetStackTopViewController();
                if (topVc == null) return null;

                return topVc.TryCast<ShopViewController2>();
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"TryGetShopVC error: {ex.Message}");
                return null;
            }
        }

        #endregion

        #region Category Management

        /// <summary>
        /// Discovers which shop categories have active MerchViews.
        /// </summary>
        private void RefreshAvailableCategories()
        {
            _availableCategories.Clear();

            try
            {
                if (_vc == null) return;

                if (IsMerchViewListActive(_vc.cardMerchViews))
                    _availableCategories.Add(Category.Cards);

                if (GetFirstActiveStructureView() != null)
                    _availableCategories.Add(Category.Structure);

                if (IsMerchViewActive(_vc.etcMerchView2))
                    _availableCategories.Add(Category.Etc);

                if (IsMerchViewActive(_vc.bundleMerchView2))
                    _availableCategories.Add(Category.Bundle);

                if (IsMerchViewActive(_vc.dpassMerchView))
                    _availableCategories.Add(Category.DPass);

                if (IsMerchViewActive(_vc.accsMerchView))
                    _availableCategories.Add(Category.Accessories);

                if (IsMerchViewActive(_vc.homeBgMerchView))
                    _availableCategories.Add(Category.HomeBg);

                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"Available categories: {string.Join(", ", _availableCategories)}");
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"RefreshAvailableCategories error: {ex.Message}");
            }
        }

        private bool IsMerchViewActive(MerchViewBase view)
        {
            try
            {
                if (view == null) return false;
                var go = view.gameObject;
                return go != null && go.activeInHierarchy;
            }
            catch { return false; }
        }

        private bool IsMerchViewListActive(Il2CppSystem.Collections.Generic.List<MerchViewBase> views)
        {
            try
            {
                if (views == null || views.Count == 0) return false;
                for (int i = 0; i < views.Count; i++)
                {
                    if (IsMerchViewActive(views[i]))
                        return true;
                }
                return false;
            }
            catch { return false; }
        }

        /// <summary>
        /// Gets the active MerchView for the current category.
        /// </summary>
        private MerchViewBase GetActiveMerchView()
        {
            try
            {
                if (_vc == null) return null;

                return _currentCategory switch
                {
                    Category.Cards => GetFirstActiveMerchView(_vc.cardMerchViews),
                    Category.Structure => GetFirstActiveStructureView(),
                    Category.Etc => _vc.etcMerchView2,
                    Category.Bundle => _vc.bundleMerchView2,
                    Category.DPass => _vc.dpassMerchView,
                    Category.Accessories => _vc.accsMerchView,
                    Category.HomeBg => _vc.homeBgMerchView,
                    _ => null
                };
            }
            catch { return null; }
        }

        private MerchViewBase GetFirstActiveMerchView(Il2CppSystem.Collections.Generic.List<MerchViewBase> views)
        {
            try
            {
                if (views == null) return null;
                for (int i = 0; i < views.Count; i++)
                {
                    if (IsMerchViewActive(views[i]))
                        return views[i];
                }
            }
            catch { }
            return null;
        }

        private MerchViewBase GetFirstActiveStructureView()
        {
            try
            {
                var views = _vc?.merchViewBases;
                if (views == null) return null;
                for (int i = 0; i < views.Count; i++)
                {
                    var view = views[i];
                    if (!IsMerchViewActive(view)) continue;
                    if (view.TryCast<StructureMerchView>() != null)
                        return view;
                }
            }
            catch { }
            return null;
        }

        #endregion

        #region Data Access

        /// <summary>
        /// Refreshes the item list from the current category's MerchView.
        /// </summary>
        private void RefreshCurrentItems()
        {
            _currentItems.Clear();

            try
            {
                var merchView = GetActiveMerchView();
                if (merchView == null) return;

                var items = merchView.contentItems;
                if (items == null) return;

                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item != null && item.gameObject != null && item.gameObject.activeInHierarchy)
                        _currentItems.Add(item);
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"RefreshCurrentItems error: {ex.Message}");
            }
        }

        /// <summary>
        /// Reads the gem balance from ShopViewController2.
        /// </summary>
        private string ReadGemBalance()
        {
            try
            {
                var gemText = _vc?.gemBalance;
                if (gemText != null)
                {
                    string text = gemText.text;
                    if (!string.IsNullOrEmpty(text))
                        return text;
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"ReadGemBalance error: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// Reads the crystal balance from HeaderViewController.crNumber.
        /// </summary>
        private string ReadCrystalBalance()
        {
            try
            {
                var namedMgr = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedMgr == null) return null;

                Il2CppYgomSystem.UI.ViewControllerManager baseMgr;
                if (!namedMgr.TryGetValue("base", out baseMgr) || baseMgr == null)
                    return null;

                var topVc = baseMgr.GetStackTopViewController();
                if (topVc == null) return null;

                var header = topVc.TryCast<HeaderViewController>();
                if (header == null) return null;

                var crText = header.crNumber;
                if (crText != null)
                {
                    string text = crText.text;
                    if (!string.IsNullOrEmpty(text) && text.Trim().Length > 0)
                        return text.Trim();
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"ReadCrystalBalance error: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// Reads all available currency balances and formats them.
        /// </summary>
        private string ReadAllBalances()
        {
            var parts = new List<string>();

            string gems = ReadGemBalance();
            if (!string.IsNullOrEmpty(gems))
                parts.Add(gems + " " + Loc.Get("shop_gems"));

            string crystals = ReadCrystalBalance();
            if (!string.IsNullOrEmpty(crystals))
                parts.Add(crystals + " " + Loc.Get("shop_crystals"));

            if (parts.Count == 0)
                return Loc.Get("shop_balance_unknown");

            return string.Join(", ", parts);
        }

        #endregion

        #region Input Processing

        private void ProcessInput()
        {
            if (_purchaseActionMode)
            {
                ProcessPurchaseActions();
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.B))
            {
                OpenPurchaseActions();
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.M))
            {
                bool next = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (next) FindProduct(true);
                else
                {
                    var owner = _vc;
                    var category = _currentCategory;
                    AccessibleTextEditor.OpenShopSearch(_productQuery,
                        () => GameStateTracker.CurrentScreen == GameScreen.Shop
                            && owner != null && TryGetShopVC() == owner && _currentCategory == category,
                        query => { _productQuery = query; FindProduct(false); });
                }
                return;
            }
            // Tab / Shift+Tab — switch category
            if (InputManager.TryConsumeKeyDown(KeyCode.Tab))
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    SwitchCategoryPrev();
                else
                    SwitchCategoryNext();
                return;
            }

            // Left / Right — navigate items
            if (InputManager.TryConsumeKeyDown(KeyCode.LeftArrow))
            {
                NavigateBy(-1);
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.RightArrow))
            {
                NavigateBy(1);
                return;
            }

            // Up / Down — page jump (5 items)
            if (InputManager.TryConsumeKeyDown(KeyCode.UpArrow))
            {
                NavigateBy(-5);
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.DownArrow))
            {
                NavigateBy(5);
                return;
            }

            // Home / End
            if (InputManager.TryConsumeKeyDown(KeyCode.Home))
            {
                if (_currentItems.Count > 0)
                {
                    _focusIndex = 0;
                    AnnounceCurrentItem();
                }
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.End))
            {
                if (_currentItems.Count > 0)
                {
                    _focusIndex = _currentItems.Count - 1;
                    AnnounceCurrentItem();
                }
                return;
            }

            // Enter — activate current item (open detail / purchase)
            if (InputManager.TryConsumeKeyDown(KeyCode.Return)
                || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter))
            {
                ActivateCurrentItem();
                return;
            }

            // G — currency balances
            if (InputManager.TryConsumeKeyDown(KeyCode.G))
            {
                string balances = ReadAllBalances();
                ScreenReader.Say(balances);
                return;
            }

            // V or I — verbose item details
            if (InputManager.TryConsumeKeyDown(KeyCode.V) || InputManager.TryConsumeKeyDown(KeyCode.I))
            {
                AnnounceCurrentItem(verbose: true);
                return;
            }

            // Space — rescan items
            if (InputManager.TryConsumeKeyDown(KeyCode.Space))
            {
                RefreshAvailableCategories();
                RefreshCurrentItems();
                string categoryName = GetCategoryName(_currentCategory);
                ScreenReader.Say(Loc.Get("shop_category", categoryName, _currentItems.Count));
                if (_currentItems.Count > 0)
                    AnnounceCurrentItem(queued: true);
                return;
            }

            // F3 — debug dump current item (debug mode only)
            if (Main.DebugMode && InputManager.TryConsumeKeyDown(KeyCode.F3))
            {
                DumpCurrentItem();
                return;
            }

            // Escape / Backspace — go back
            if (InputManager.TryConsumeKeyDown(KeyCode.Escape)
                || InputManager.TryConsumeKeyDown(KeyCode.Backspace))
            {
                GoBack();
                return;
            }
        }

        #endregion

        #region Navigation

        private void FindProduct(bool next)
        {
            if (string.IsNullOrWhiteSpace(_productQuery))
            {
                ScreenReader.Say(Loc.Get("shop_search_empty"));
                return;
            }

            var focused = _focusIndex >= 0 && _focusIndex < _currentItems.Count ? _currentItems[_focusIndex] : null;
            RefreshCurrentItems();
            int current = focused == null ? -1 : _currentItems.FindIndex(i => i == focused);
            _focusIndex = current >= 0 ? current : 0;
            int found = ShopSearchPolicy.Find(_currentItems.Count, current, next, _productQuery,
                i => ProductName(_currentItems[i]));
            if (found < 0) ScreenReader.Say(Loc.Get("shop_search_not_found", _productQuery));
            else { _focusIndex = found; AnnounceCurrentItem(); }
        }

        private string ProductName(MerchViewContentItem item)
        {
            try
            {
                if (item == null) return null;
                string eventName = GetEventPotion(item, out _);
                if (eventName != null) return eventName;
                string nativeName = ReadDisplayedItemName(item, out _, out _);
                if (nativeName != null) return nativeName;
                if (!item.isReady) return null;
                var pack = item.TryCast<ArtItem>();
                if (pack != null) return GetArtItemName(pack);
                var bundle = item.TryCast<BundleLineupItem>();
                if (bundle != null) return SafeReadText(bundle.titleLabel);
                var trainer = item.TryCast<Trainer2Item>();
                if (trainer != null) return SafeReadText(trainer.titleLabel);
                var standard = item.TryCast<StandardItem>();
                return standard == null ? ExtractItemTextFallback(item) : SafeReadText(standard.titleLabel);
            }
            catch { return null; }
        }

        private void OpenPurchaseActions(bool announceInstructions = true)
        {
            _purchaseActionMode = false;
            _purchaseActions.Clear();
            if (_focusIndex < 0 || _focusIndex >= _currentItems.Count) return;
            var item = _currentItems[_focusIndex];
            if (item == null) return;
            _purchaseOwner = item;
            _purchaseRoot = item.gameObject;
            _purchaseUsesBoxView = false;
            _purchaseActions.AddRange(PurchaseAccessibility.Find(_purchaseRoot));

            // A single native box page can place its purchase controls on a
            // sibling content panel, not inside the focused box header.
            // Never search the entire controller or adjacent products.
            var boxRoot = GetSingleBoxPurchaseRoot(item);
            if (boxRoot != null)
            {
                var boxActions = PurchaseAccessibility.Find(boxRoot);
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"Box purchase scan: item={_purchaseActions.Count}, view={boxActions.Count}");
                if (boxActions.Count > _purchaseActions.Count)
                {
                    _purchaseActions.Clear();
                    _purchaseActions.AddRange(boxActions);
                    _purchaseRoot = boxRoot;
                    _purchaseUsesBoxView = true;
                }
            }

            if (_purchaseActions.Count == 0)
            {
                ScreenReader.Say(Loc.Get("ui_shop_no_actions"));
                return;
            }
            _purchaseActionMode = true;
            _purchaseActionIndex = 0;
            AnnouncePurchaseAction(announceInstructions);
        }

        private GameObject GetSingleBoxPurchaseRoot(MerchViewContentItem owner)
        {
            if (_currentCategory != Category.Cards || owner == null || owner.TryCast<ArtItemBox>() == null)
                return null;
            var view = GetActiveMerchView();
            if (view == null || !view.gameObject.activeInHierarchy || !owner.transform.IsChildOf(view.transform))
                return null;
            var items = view.contentItems;
            if (items == null) return null;
            int boxCount = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var other = items[i];
                if (other == null || !other.gameObject.activeInHierarchy) continue;
                if (other.TryCast<ArtItemBox>() != null)
                {
                    if (++boxCount > 1 || other != owner) return null;
                }
                else if (other.TryCast<ArtItem>() != null || other.TryCast<StandardItem>() != null
                    || other.TryCast<BundleLineupItem>() != null || other.TryCast<Trainer2Item>() != null)
                    return null;
            }
            return boxCount == 1 ? view.gameObject : null;
        }

        private void AnnouncePurchaseAction(bool announceInstructions = false)
        {
            var button = _purchaseActions[_purchaseActionIndex];
            _announcedPurchaseLabel = PurchaseOptionLabel(button);
            string intro = announceInstructions ? Loc.Get("ui_shop_product_action", _purchaseActions.Count) : null;
            ScreenReader.Say(ShopSearchPolicy.PurchaseAnnouncement(intro, _announcedPurchaseLabel));
        }

        private string PurchaseOptionLabel(PurchaseButton button)
        {
            string price = ExtractPriceFromButton(button);
            string quantity = SafeReadText(button.Label);
            string combined = ShopSearchPolicy.JoinPurchaseLabel(quantity, price);
            return string.IsNullOrWhiteSpace(combined) ? PurchaseAccessibility.Label(button) : combined;
        }

        private void ProcessPurchaseActions()
        {
            if (InputManager.TryConsumeKeyDown(KeyCode.Escape)
                || InputManager.TryConsumeKeyDown(KeyCode.Backspace))
            {
                _purchaseActionMode = false;
                _purchaseActions.Clear();
                AnnounceCurrentItem();
                return;
            }
            if (InputManager.TryConsumeListBoundary(_purchaseActions.Count, out int boundaryIndex))
            {
                _purchaseActionIndex = boundaryIndex;
                AnnouncePurchaseAction();
                return;
            }

            if (InputManager.TryConsumeKeyDown(KeyCode.LeftArrow)
                || InputManager.TryConsumeKeyDown(KeyCode.UpArrow))
            {
                _purchaseActionIndex = (_purchaseActionIndex + _purchaseActions.Count - 1) % _purchaseActions.Count;
                AnnouncePurchaseAction();
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.RightArrow)
                || InputManager.TryConsumeKeyDown(KeyCode.DownArrow))
            {
                _purchaseActionIndex = (_purchaseActionIndex + 1) % _purchaseActions.Count;
                AnnouncePurchaseAction();
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Return)
                || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter))
            {
                if (_operationCooldown > 0f) return;
                var button = _purchaseActions[_purchaseActionIndex];
                var item = _focusIndex >= 0 && _focusIndex < _currentItems.Count ? _currentItems[_focusIndex] : null;
                var liveRoot = _purchaseUsesBoxView ? GetSingleBoxPurchaseRoot(item) : item?.gameObject;
                if (item == null || item != _purchaseOwner || !item.isReady || !item.gameObject.activeInHierarchy
                    || liveRoot == null || liveRoot != _purchaseRoot
                    || !PurchaseAccessibility.IsAvailable(button)
                    || (button.gameObject != liveRoot && !button.transform.IsChildOf(liveRoot.transform)))
                {
                    ScreenReader.Say(Loc.Get("ui_action_unavailable"));
                    _purchaseActionMode = false;
                    return;
                }
                // Dynamic price or availability text can change while the menu is open.
                // Read the updated option first; require a fresh activation.
                if (!string.Equals(_announcedPurchaseLabel, PurchaseOptionLabel(button), StringComparison.Ordinal))
                {
                    AnnouncePurchaseAction();
                    return;
                }
                // One native action for the explicitly chosen option.
                button.OnTouch();
                _purchaseActionMode = false;
                _operationCooldown = OperationCooldownTime;
                return;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Tab)) AnnouncePurchaseAction();
            if (InputManager.TryConsumeKeyDown(KeyCode.Space)) OpenPurchaseActions(announceInstructions: false);
        }

        private void SwitchCategoryNext()
        {
            if (_availableCategories.Count == 0) return;

            int idx = _availableCategories.IndexOf(_currentCategory);
            idx = (idx + 1) % _availableCategories.Count;
            _currentCategory = _availableCategories[idx];
            OnCategoryChanged();
        }

        private void SwitchCategoryPrev()
        {
            if (_availableCategories.Count == 0) return;

            int idx = _availableCategories.IndexOf(_currentCategory);
            idx = (idx - 1 + _availableCategories.Count) % _availableCategories.Count;
            _currentCategory = _availableCategories[idx];
            OnCategoryChanged();
        }

        private void OnCategoryChanged()
        {
            RefreshCurrentItems();
            _focusIndex = 0;

            string categoryName = GetCategoryName(_currentCategory);
            ScreenReader.Say(Loc.Get("shop_category", categoryName, _currentItems.Count));

            if (_currentItems.Count > 0)
                AnnounceCurrentItem(queued: true);

            DebugLogger.Log(LogCategory.Handler, "Shop",
                $"Category: {_currentCategory}, {_currentItems.Count} items");
        }

        private void NavigateBy(int delta)
        {
            if (_currentItems.Count == 0)
            {
                ScreenReader.Say(Loc.Get("shop_no_items"));
                return;
            }

            _focusIndex += delta;
            if (_focusIndex < 0) _focusIndex = 0;
            if (_focusIndex >= _currentItems.Count) _focusIndex = _currentItems.Count - 1;

            AnnounceCurrentItem();
        }

        #endregion

        #region Item Activation

        /// <summary>
        /// Activates the current item. Behavior varies by item type:
        /// ArtItem/ArtItemBox → OnClickInfo() to open pack details.
        /// BundleLineupItem → OnInformation().
        /// Other items open the explicit purchase-options list without activating an item.
        /// </summary>
        private void ActivateCurrentItem()
        {
            if (_operationCooldown > 0f) return;
            if (_currentItems.Count == 0 || _focusIndex < 0 || _focusIndex >= _currentItems.Count) return;

            var item = _currentItems[_focusIndex];
            if (item == null) return;

            try
            {
                // ArtItem (card packs/boxes) — open detail screen
                var artItem = item.TryCast<ArtItem>();
                if (artItem != null)
                {
                    artItem.OnClickInfo();
                    DebugLogger.Log(LogCategory.Handler, "Shop",
                        $"Called OnClickInfo on ArtItem at index {_focusIndex}");
                    _operationCooldown = OperationCooldownTime;
                    return;
                }

                // BundleLineupItem — open information or first purchase button
                var bundleItem = item.TryCast<BundleLineupItem>();
                if (bundleItem != null)
                {
                    bundleItem.OnInformation();
                    DebugLogger.Log(LogCategory.Handler, "Shop",
                        $"Called OnInformation on BundleLineupItem at index {_focusIndex}");
                    _operationCooldown = OperationCooldownTime;
                    return;
                }

                OpenPurchaseActions();
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"ActivateCurrentItem error: {ex.Message}");
                ScreenReader.Say(Loc.Get("shop_activate_error"));
            }
        }

        private void GoBack()
        {
            try
            {
                var namedMgr = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedMgr == null) return;

                Il2CppYgomSystem.UI.ViewControllerManager contentMgr;
                if (!namedMgr.TryGetValue("content", out contentMgr) || contentMgr == null)
                    return;

                var topVc = contentMgr.GetStackTopViewController();
                topVc?.SendBack();
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"GoBack error: {ex.Message}");
            }
        }

        #endregion

        #region Announcements

        private void AnnounceCurrentItem(bool verbose = false, bool queued = false)
        {
            if (_currentItems.Count == 0)
            {
                ScreenReader.Say(Loc.Get("shop_no_items"));
                return;
            }

            if (_focusIndex < 0 || _focusIndex >= _currentItems.Count)
                _focusIndex = 0;

            var item = _currentItems[_focusIndex];
            if (item == null)
            {
                ScreenReader.Say(Loc.Get("shop_no_items"));
                return;
            }

            int pos = _focusIndex + 1;
            int total = _currentItems.Count;
            string itemText = verbose ? FormatItemVerbose(item) : FormatItemCompact(item);
            string announcement = Loc.Get("shop_item_position", pos, total, itemText);

            if (queued)
                ScreenReader.SayQueued(announcement);
            else
                ScreenReader.Say(announcement);
        }

        /// <summary>
        /// Compact item format: name + price/stock info.
        /// Dispatches to type-specific formatters.
        /// </summary>
        // Read the native event card when the controller's readiness flag
        // disagrees with its displayed content. Never relax purchase checks.
        private string GetEventPotion(MerchViewContentItem item, out GameObject scope)
        {
            scope = item?.gameObject;
            if (_currentCategory != Category.Etc || scope == null || !scope.activeInHierarchy) return null;
            var standard = item.TryCast<StandardItem>();
            var title = standard?.titleLabel;
            string name = title != null && title.gameObject.activeInHierarchy
                ? ShopSearchPolicy.NativeEventPotionName(SafeReadText(title)) : null;
            name ??= AccessibleUiText.ReadParts(scope).Select(ShopSearchPolicy.NativeEventPotionName)
                .FirstOrDefault(n => n != null);
            if (name != null || _currentItems.Count != 1) return name;
            var view = GetActiveMerchView()?.gameObject;
            if (view == null || !view.activeInHierarchy || !scope.transform.IsChildOf(view.transform)) return null;
            // This single native product layout may bind the visible caption
            // and price beside the wrapper rather than below it.
            var names = AccessibleUiText.ReadParts(view).Select(ShopSearchPolicy.NativeEventPotionName)
                .Where(n => n != null).Distinct().ToArray();
            if (names.Length != 1) return null;
            scope = view;
            return names[0];
        }

        private string FormatEventPotion(MerchViewContentItem item, bool verbose)
        {
            string name = GetEventPotion(item, out var scope);
            if (name == null) return null;
            var parts = new List<string> { name };
            string price = GetAllPricesFromGameObject(scope);
            if (string.IsNullOrWhiteSpace(price))
            {
                var standard = item.TryCast<StandardItem>();
                var tag = standard?.priceTag;
                if (tag != null && tag.gameObject.activeInHierarchy)
                    price = SafeReadText(tag);
            }
            var general = item.TryCast<GeneralItem2>();
            string livePrice = null;
            bool regularPotion = ShopSearchPolicy.IsRegularEventPotion(name);
            if (regularPotion)
            {
                if (general == null && _currentItems.Count == 1)
                {
                    var view = GetActiveMerchView()?.gameObject;
                    if (view != null && scope.transform.IsChildOf(view.transform))
                    {
                        var matches = new List<GeneralItem2>();
                        foreach (var row in view.GetComponentsInChildren<GeneralItem2>(false))
                        {
                            var title = row?.titleLabel;
                            if (title != null && title.gameObject.activeInHierarchy
                                && ShopSearchPolicy.IsRegularEventPotion(SafeReadText(title)))
                                matches.Add(row);
                        }
                        if (matches.Count == 1) general = matches[0];
                    }
                }
                livePrice = EventShopPriceBindings.Read(general, Loc.Get("shop_crystals"));
            }
            // Prefer the price rendered/bound to the native buy button, not numbers
            // elsewhere in the item caption or the overall shop.
            price = ShopSearchPolicy.NativeEventPotionPrice(name, livePrice ?? price, null,
                Loc.Get("shop_crystals"), Loc.Get("shop_event_crystal_amount_unreadable"));
            if (!string.IsNullOrWhiteSpace(price)) parts.Add(price);
            if (verbose)
            {
                var caption = item.TryCast<StandardItem>()?.caption;
                if (caption != null && caption.gameObject.activeInHierarchy)
                {
                    string text = SafeReadText(caption);
                    if (!string.IsNullOrWhiteSpace(text)) parts.Add(text);
                }
            }
            return string.Join(". ", parts);
        }

        private readonly HashSet<string> _displayedItemTrace = new();
        private bool IsGeneralItemCategory => _currentCategory == Category.Etc
            || _currentCategory == Category.Accessories || _currentCategory == Category.HomeBg;

        private string ActiveRowText(Text text, GameObject scope)
        {
            if (text == null || scope == null || !scope.activeInHierarchy || !text.gameObject.activeInHierarchy
                || !(text.gameObject == scope || text.transform.IsChildOf(scope.transform))) return null;
            return SafeReadText(text);
        }

        private string ReadDisplayedItemName(MerchViewContentItem item, out GeneralItem2 general, out StandardItem standard)
        {
            general = null; standard = null;
            if (!IsGeneralItemCategory || item == null || item.gameObject == null
                || !item.gameObject.activeInHierarchy) return null;
            try
            {
                var scope = item.gameObject;
                general = item.TryCast<GeneralItem2>();
                if (general == null)
                {
                    var rows = scope.GetComponentsInChildren<GeneralItem2>(false)
                        .Where(r=>r != null && r.gameObject.activeInHierarchy).ToArray();
                    if (rows.Length == 1) general = rows[0];
                }
                standard = item.TryCast<StandardItem>();
                string raw = general != null ? ActiveRowText(general.titleLabel,general.gameObject)
                    : standard != null ? ActiveRowText(standard.titleLabel,standard.gameObject)
                    : item.TryCast<Trainer2Item>() is Trainer2Item trainer ? ActiveRowText(trainer.titleLabel,scope)
                    : item.TryCast<CCardExtItem>() is CCardExtItem cardExt ? ActiveRowText(cardExt.titleLabel,scope)
                    : item.TryCast<DeckExt2Item>() is DeckExt2Item deckExt ? ActiveRowText(deckExt.titleLabel,scope)
                    : null;
                string name = ShopSearchPolicy.NativeProductTitle(raw,Loc.Get("shop_item_loading"),Loc.Get("shop_unknown_item"));
                string desc = $"{_currentCategory} index={_focusIndex} type={item.GetIl2CppType()?.Name} ready={item.isReady} general={general!=null} standard={standard!=null} nativeTitle={name ?? "(none)"}";
                if (_displayedItemTrace.Add(desc)) MelonLogger.Msg("[ShopItemDisplay] "+desc);
                return name;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler,"ShopItemDisplay",ex.Message);
                return null;
            }
        }

        private string FormatDisplayedItem(MerchViewContentItem item,bool verbose)
        {
            string name = ReadDisplayedItemName(item,out var general,out var standard);
            if (name == null) return null;
            var parts = new List<string>{name};
            if (general != null)
            {
                string price = EventShopPriceBindings.ReadGeneral(general) ?? GetAllPricesFromGameObject(general.gameObject);
                if (!string.IsNullOrWhiteSpace(price)) parts.Add(price);
                if (verbose)
                {
                    foreach (var field in new[]{general.itemNum,general.caption,general.possText,general.stockText,
                        general.limitNum,general.limitDate,general.salesPeriod})
                    {
                        string value = ActiveRowText(field,general.gameObject);
                        if (!string.IsNullOrWhiteSpace(value) && !parts.Contains(value)) parts.Add(value);
                    }
                }
            }
            else if (standard != null)
            {
                // Retain existing formatting only for the exact row with a visible native name.
                var price=GetItemPrice(standard);
                if (!string.IsNullOrWhiteSpace(price)) parts.Add(price);
                if (verbose)
                {
                    foreach (var field in new[]{standard.caption,standard.limit,standard.saleDate})
                    {
                        string value=ActiveRowText(field,standard.gameObject);
                        if (!string.IsNullOrWhiteSpace(value) && !parts.Contains(value)) parts.Add(value);
                    }
                }
            }
            else if (item.TryCast<Trainer2Item>() is Trainer2Item trainer)
            {
                AddExtraNativeField(parts,ActiveRowText(trainer.priceTag,item.gameObject));
                if (verbose)
                    foreach (var field in new[]{trainer.caption,trainer.limit,trainer.limitNum,trainer.saleDate})
                        AddExtraNativeField(parts,ActiveRowText(field,item.gameObject));
            }
            else if (item.TryCast<CCardExtItem>() is CCardExtItem cardExt)
            {
                // Selector and stock refer to the currently displayed extension option.
                AddExtraNativeField(parts,ActiveRowText(cardExt.selectorLabel,item.gameObject));
                AddExtraNativeField(parts,ActiveRowText(cardExt.priceTag,item.gameObject));
                if (verbose)
                    foreach (var field in new[]{cardExt.caption,cardExt.stockNum,cardExt.limit,cardExt.saleDate})
                        AddExtraNativeField(parts,ActiveRowText(field,item.gameObject));
            }
            else if (item.TryCast<DeckExt2Item>() is DeckExt2Item deckExt)
            {
                AddExtraNativeField(parts,ActiveRowText(deckExt.charaName,item.gameObject));
                AddExtraNativeField(parts,ActiveRowText(deckExt.priceTag,item.gameObject));
                if (verbose)
                    foreach (var field in new[]{deckExt.caption,deckExt.stockNum,deckExt.limit,deckExt.saleDate})
                        AddExtraNativeField(parts,ActiveRowText(field,item.gameObject));
            }
            return string.Join(verbose ? "。 " : "，",parts);
        }

        private static void AddExtraNativeField(List<string> fields,string value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !fields.Contains(value)) fields.Add(value);
        }

        private string FormatItemCompact(MerchViewContentItem item)
        {
            try
            {
                string eventProduct = FormatEventPotion(item, verbose: false);
                if (eventProduct != null) return eventProduct;
                string displayed = FormatDisplayedItem(item, false);
                if (displayed != null) return displayed;
                if (!item.isReady)
                    return Loc.Get("shop_item_loading");

                // ArtItemBox (check before ArtItem — it's a subclass)
                var artItemBox = item.TryCast<ArtItemBox>();
                if (artItemBox != null)
                    return FormatArtItemBoxCompact(artItemBox);

                // ArtItem (card packs)
                var artItem = item.TryCast<ArtItem>();
                if (artItem != null)
                    return FormatArtItemCompact(artItem);

                // BundleLineupItem
                var bundleItem = item.TryCast<BundleLineupItem>();
                if (bundleItem != null)
                    return FormatBundleItemCompact(bundleItem);

                // Trainer2Item
                var trainerItem = item.TryCast<Trainer2Item>();
                if (trainerItem != null)
                    return FormatTrainerItemCompact(trainerItem);

                // StandardItem
                var standardItem = item.TryCast<StandardItem>();
                if (standardItem != null)
                    return FormatStandardItemCompact(standardItem);

                // Fallback
                return ExtractItemTextFallback(item);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"FormatItemCompact error: {ex.Message}");
                return Loc.Get("shop_unknown_item");
            }
        }

        /// <summary>
        /// Verbose item format: compact info + description + limit + sale info.
        /// </summary>
        private string FormatItemVerbose(MerchViewContentItem item)
        {
            try
            {
                string eventProduct = FormatEventPotion(item, verbose: true);
                if (eventProduct != null) return eventProduct;
                string displayed = FormatDisplayedItem(item, true);
                if (displayed != null) return displayed;
                if (!item.isReady)
                    return Loc.Get("shop_item_loading");

                var artItemBox = item.TryCast<ArtItemBox>();
                if (artItemBox != null)
                    return FormatArtItemBoxVerbose(artItemBox);

                var artItem = item.TryCast<ArtItem>();
                if (artItem != null)
                    return FormatArtItemVerbose(artItem);

                var bundleItem = item.TryCast<BundleLineupItem>();
                if (bundleItem != null)
                    return FormatBundleItemVerbose(bundleItem);

                var trainerItem = item.TryCast<Trainer2Item>();
                if (trainerItem != null)
                    return FormatTrainerItemVerbose(trainerItem);

                var standardItem = item.TryCast<StandardItem>();
                if (standardItem != null)
                    return FormatStandardItemVerbose(standardItem);

                return ExtractItemTextFallback(item);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"FormatItemVerbose error: {ex.Message}");
                return Loc.Get("shop_unknown_item");
            }
        }

        #endregion

        #region ArtItem Formatting

        /// <summary>
        /// Extracts the name of a card pack from its dataSource dictionary or child text.
        /// ArtItem titles are images, so we try dataSource keys then child text scan.
        /// </summary>
        private string GetArtItemName(ArtItem artItem)
        {
            // Try dataSource dictionary for a name key
            try
            {
                var ds = artItem.dataSource;
                if (ds != null)
                {
                    // Common keys: "name", "title", "packName"
                    foreach (var key in new[] { "name", "title", "packName", "nameText" })
                    {
                        Il2CppSystem.Object val;
                        if (ds.TryGetValue(key, out val) && val != null)
                        {
                            string name = val.ToString();
                            if (!string.IsNullOrEmpty(name))
                                return LabelExtractor.StripRichText(name);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"GetArtItemName dataSource error: {ex.Message}");
            }

            // Fallback: scan child Text components
            return ExtractChildTexts(artItem.gameObject);
        }

        private string FormatArtItemCompact(ArtItem artItem)
        {
            var parts = new List<string>();

            string name = GetArtItemName(artItem);
            if (!string.IsNullOrEmpty(name))
                parts.Add(name);
            else
                parts.Add(Loc.Get("shop_card_pack"));

            // Scan for purchase buttons and prices within the item
            string prices = GetAllPricesFromGameObject(artItem.gameObject);
            if (!string.IsNullOrEmpty(prices))
                parts.Add(prices);

            return parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("shop_unknown_item");
        }

        private string FormatArtItemVerbose(ArtItem artItem)
        {
            var parts = new List<string>();
            parts.Add(FormatArtItemCompact(artItem));

            string packIdStr = "Pack " + artItem.packId;
            parts.Add(packIdStr);

            return string.Join(". ", parts);
        }

        private string FormatArtItemBoxCompact(ArtItemBox artItemBox)
        {
            var parts = new List<string>();

            string name = GetArtItemName(artItemBox);
            if (!string.IsNullOrEmpty(name))
                parts.Add(name);
            else
                parts.Add(Loc.Get("shop_card_pack"));

            // Stock counter (packs remaining in box)
            string stock = SafeReadText(artItemBox.stockCounter);
            if (!string.IsNullOrEmpty(stock))
                parts.Add(Loc.Get("shop_remaining", stock));

            // Pack count
            string packsText = SafeReadText(artItemBox.packs);
            if (!string.IsNullOrEmpty(packsText))
                parts.Add(packsText + " " + Loc.Get("shop_packs_label"));

            // Prices
            string prices = GetAllPricesFromGameObject(artItemBox.gameObject);
            if (!string.IsNullOrEmpty(prices))
                parts.Add(prices);

            return parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("shop_unknown_item");
        }

        private string FormatArtItemBoxVerbose(ArtItemBox artItemBox)
        {
            var parts = new List<string>();
            parts.Add(FormatArtItemBoxCompact(artItemBox));

            string packIdStr = "Pack " + artItemBox.packId;
            parts.Add(packIdStr);

            return string.Join(". ", parts);
        }

        #endregion

        #region BundleLineupItem Formatting

        private string FormatBundleItemCompact(BundleLineupItem bundleItem)
        {
            var parts = new List<string>();

            string title = SafeReadText(bundleItem.titleLabel);
            if (!string.IsNullOrEmpty(title))
                parts.Add(title);

            // Stock info
            try
            {
                int stock = bundleItem.Stock;
                if (stock > 0)
                    parts.Add(Loc.Get("shop_remaining", stock.ToString()));
            }
            catch { }

            // Get prices from purchase buttons
            string prices = GetAllPricesFromGameObject(bundleItem.gameObject);
            if (!string.IsNullOrEmpty(prices))
                parts.Add(prices);

            if (parts.Count == 0)
                return ExtractItemTextFallback(bundleItem);

            return string.Join(", ", parts);
        }

        private string FormatBundleItemVerbose(BundleLineupItem bundleItem)
        {
            var parts = new List<string>();
            parts.Add(FormatBundleItemCompact(bundleItem));

            // Card count
            try
            {
                var cards = bundleItem.Cards;
                if (cards != null && cards.Count > 0)
                    parts.Add(Loc.Get("shop_contains_cards", cards.Count));
            }
            catch { }

            return string.Join(". ", parts);
        }

        #endregion

        #region Trainer2Item Formatting

        private string FormatTrainerItemCompact(Trainer2Item trainerItem)
        {
            var parts = new List<string>();

            string title = SafeReadText(trainerItem.titleLabel);
            if (!string.IsNullOrEmpty(title))
                parts.Add(title);

            string price = SafeReadText(trainerItem.priceTag);
            if (!string.IsNullOrEmpty(price))
                parts.Add(price);

            try
            {
                if (trainerItem.isSale)
                    parts.Add(Loc.Get("shop_item_sale"));
            }
            catch { }

            if (parts.Count == 0)
                return ExtractItemTextFallback(trainerItem);

            return string.Join(", ", parts);
        }

        private string FormatTrainerItemVerbose(Trainer2Item trainerItem)
        {
            var parts = new List<string>();
            parts.Add(FormatTrainerItemCompact(trainerItem));

            string caption = SafeReadText(trainerItem.caption);
            if (!string.IsNullOrEmpty(caption))
                parts.Add(caption);

            string limit = SafeReadText(trainerItem.limit);
            if (!string.IsNullOrEmpty(limit))
                parts.Add(Loc.Get("shop_item_limit", limit));

            try
            {
                if (trainerItem.isSale)
                {
                    string saleDate = SafeReadText(trainerItem.saleDate);
                    if (!string.IsNullOrEmpty(saleDate))
                        parts.Add(Loc.Get("shop_item_sale_date", saleDate));
                }
            }
            catch { }

            return string.Join(". ", parts);
        }

        #endregion

        #region StandardItem Formatting

        private string FormatStandardItemCompact(StandardItem item)
        {
            var parts = new List<string>();

            string title = SafeReadText(item.titleLabel);
            if (!string.IsNullOrEmpty(title))
                parts.Add(title);

            string price = GetItemPrice(item);
            if (!string.IsNullOrEmpty(price))
                parts.Add(price);

            try
            {
                if (item.isSale)
                    parts.Add(Loc.Get("shop_item_sale"));
            }
            catch { }

            if (parts.Count == 0)
                return ExtractItemTextFallback(item);

            return string.Join(", ", parts);
        }

        private string FormatStandardItemVerbose(StandardItem item)
        {
            var parts = new List<string>();
            parts.Add(FormatStandardItemCompact(item));

            string caption = SafeReadText(item.caption);
            if (!string.IsNullOrEmpty(caption))
                parts.Add(caption);

            string limit = SafeReadText(item.limit);
            if (!string.IsNullOrEmpty(limit))
                parts.Add(Loc.Get("shop_item_limit", limit));

            try
            {
                if (item.isSale)
                {
                    string saleDate = SafeReadText(item.saleDate);
                    if (!string.IsNullOrEmpty(saleDate))
                        parts.Add(Loc.Get("shop_item_sale_date", saleDate));
                }
            }
            catch { }

            return string.Join(". ", parts);
        }

        /// <summary>
        /// Gets the price text from a StandardItem.
        /// </summary>
        private string GetItemPrice(StandardItem item)
        {
            try
            {
                string priceTag = SafeReadText(item.priceTag);
                if (!string.IsNullOrEmpty(priceTag))
                    return priceTag;

                return GetAllPricesFromGameObject(item.purchaseButton) ?? GetAllPricesFromGameObject(item.gameObject);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"GetItemPrice error: {ex.Message}");
            }
            return null;
        }

        #endregion

        #region Price Extraction

        /// <summary>
        /// Scans a GameObject for all PurchaseButton variants and extracts price info.
        /// Returns a consolidated string like "50 Gems" or "$4.99, 50 Gems".
        /// </summary>
        private string GetAllPricesFromGameObject(GameObject go)
        {
            if (go == null) return null;

            try
            {
                var priceParts = new List<string>();

                var purchaseButtons = go.GetComponentsInChildren<PurchaseButton>(false);
                if (purchaseButtons != null)
                {
                    for (int i = 0; i < purchaseButtons.Count; i++)
                    {
                        var btn = purchaseButtons[i];
                        if (btn == null) continue;

                        string price = ExtractPriceFromButton(btn);
                        if (!string.IsNullOrEmpty(price) && !priceParts.Contains(price))
                            priceParts.Add(price);
                    }
                }

                return priceParts.Count > 0 ? string.Join(" / ", priceParts) : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// Extracts price text from a single PurchaseButton, checking all variants.
        /// </summary>
        private string ExtractPriceFromButton(PurchaseButton btn)
        {
            try
            {
                // Check if sold out
                var soldOut = btn.TryCast<PurchaseButtonSoldOut>();
                if (soldOut != null)
                    return Loc.Get("shop_item_sold_out");

                // PurchaseButtonGem — gem prices
                var gemBtn = btn.TryCast<PurchaseButtonGem>();
                if (gemBtn != null)
                {
                    string gemPrice = SafeReadText(gemBtn.GemPrice);
                    if (!string.IsNullOrEmpty(gemPrice))
                    {
                        string result = gemPrice + " " + Loc.Get("shop_gems");
                        // Append limit if present
                        string limit = SafeReadText(gemBtn._limit);
                        string limitNum = SafeReadText(gemBtn._limitnum);
                        if (!string.IsNullOrEmpty(limitNum))
                            result += " (" + Loc.Get("shop_item_limit", limitNum) + ")";
                        return result;
                    }
                }

                // PurchaseButtonSale — real money / crystal prices
                var saleBtn = btn.TryCast<PurchaseButtonSale>();
                if (saleBtn != null)
                {
                    string amount = SafeReadText(saleBtn.RMPrice);
                    string bonus = SafeReadText(saleBtn.BonusSum);
                    var crystalPanel = saleBtn.crstPrice;
                    bool crystalVisible = crystalPanel != null && crystalPanel.activeInHierarchy;
                    string crystalAmount = null;
                    if (crystalVisible)
                    {
                        var crystalText = crystalPanel.GetComponentInChildren<Text>();
                        crystalAmount = SafeReadText(crystalText);
                        if (string.IsNullOrWhiteSpace(crystalAmount))
                            crystalAmount = AccessibleUiText.ReadParts(crystalPanel)
                                .Find(ShopSearchPolicy.IsBareAmount);
                    }
                    // Some sale layouts expose the crystal amount in the general
                    // price field. Only attach the crystal unit when its native
                    // payment panel is visible; never infer it from the amount.
                    string price = ShopSearchPolicy.ResolveSalePrice(crystalVisible, crystalAmount,
                        amount, Loc.Get("shop_crystals"));
                    if (!string.IsNullOrWhiteSpace(price))
                    {
                        if (!string.IsNullOrWhiteSpace(bonus))
                            return price + " (+" + bonus + " " + Loc.Get("shop_bonus") + ")";
                        return price;
                    }

                    // Limit info
                    string saleLimit = SafeReadText(saleBtn._limit);
                    string saleLimitNum = SafeReadText(saleBtn._limitnum);
                    if (!string.IsNullOrEmpty(saleLimitNum))
                        return Loc.Get("shop_item_limit", saleLimitNum);
                }

                // Base PurchaseButton — generic label
                if (btn.isGemPurchase)
                {
                    string label = SafeReadText(btn.Label);
                    if (!string.IsNullOrEmpty(label))
                        return label + " " + Loc.Get("shop_gems");
                }
                else
                {
                    string label = SafeReadText(btn.Label);
                    if (!string.IsNullOrEmpty(label))
                        return label;
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Shop",
                    $"ExtractPriceFromButton error: {ex.Message}");
            }
            return null;
        }

        #endregion

        #region Text Extraction Fallback

        /// <summary>
        /// Extracts readable text from child Text components.
        /// </summary>
        private string ExtractChildTexts(GameObject go)
        {
            if (go == null) return null;

            try
            {
                var texts = go.GetComponentsInChildren<Text>(false);
                if (texts == null) return null;

                var parts = new List<string>();
                for (int i = 0; i < texts.Count; i++)
                {
                    var text = texts[i];
                    if (text == null) continue;
                    string val = text.text;
                    if (string.IsNullOrEmpty(val) || val.Trim().Length == 0) continue;

                    string clean = LabelExtractor.StripRichText(val.Trim());
                    if (!string.IsNullOrEmpty(clean) && !parts.Contains(clean))
                        parts.Add(clean);
                }
                return parts.Count > 0 ? string.Join(", ", parts) : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// Fallback: extract text from item using LabelExtractor then child Text scan.
        /// </summary>
        private string ExtractItemTextFallback(MerchViewContentItem item)
        {
            try
            {
                var go = item.gameObject;
                if (go == null) return Loc.Get("shop_unknown_item");

                string label = LabelExtractor.GetLabel(go);
                if (!string.IsNullOrEmpty(label) && label != "Button")
                    return label;

                string childTexts = ExtractChildTexts(go);
                if (!string.IsNullOrEmpty(childTexts))
                    return childTexts;

                return Loc.Get("shop_unknown_item");
            }
            catch
            {
                return Loc.Get("shop_unknown_item");
            }
        }

        #endregion

        #region Debug

        /// <summary>
        /// Dumps detailed information about the current item to the debug log and screen reader.
        /// </summary>
        private void DumpCurrentItem()
        {
            if (_currentItems.Count == 0 || _focusIndex < 0 || _focusIndex >= _currentItems.Count)
            {
                ScreenReader.Say("No item to dump.");
                return;
            }

            var item = _currentItems[_focusIndex];
            if (item == null)
            {
                ScreenReader.Say("Item is null.");
                return;
            }

            var lines = new List<string>();
            string typeName = item.GetIl2CppType()?.Name ?? "Unknown";
            lines.Add($"Type: {typeName}");
            lines.Add($"GO: {item.gameObject?.name ?? "null"}");
            lines.Add($"isReady: {item.isReady}");

            // ArtItem fields
            var artItem = item.TryCast<ArtItem>();
            if (artItem != null)
            {
                lines.Add($"packId: {artItem.packId}");
                lines.Add($"titlePath: {artItem.titlePath ?? "null"}");
                lines.Add($"mainPath: {artItem.mainPath ?? "null"}");
                lines.Add($"infoUrl: {artItem.infoUrl ?? "null"}");

                // Dump dataSource keys
                try
                {
                    var ds = artItem.dataSource;
                    if (ds != null)
                    {
                        var enumerator = ds.GetEnumerator();
                        while (enumerator.MoveNext())
                        {
                            var kv = enumerator.Current;
                            string key = kv.Key;
                            string val = kv.Value?.ToString() ?? "null";
                            if (val.Length > 80) val = val.Substring(0, 80) + "...";
                            lines.Add($"  ds[{key}] = {val}");
                        }
                    }
                    else
                    {
                        lines.Add("dataSource: null");
                    }
                }
                catch (Exception ex)
                {
                    lines.Add($"dataSource error: {ex.Message}");
                }
            }

            // ArtItemBox extra fields
            var artItemBox = item.TryCast<ArtItemBox>();
            if (artItemBox != null)
            {
                lines.Add($"stockCounter: {SafeReadText(artItemBox.stockCounter) ?? "null"}");
                lines.Add($"packs: {SafeReadText(artItemBox.packs) ?? "null"}");
            }

            // BundleLineupItem fields
            var bundleItem = item.TryCast<BundleLineupItem>();
            if (bundleItem != null)
            {
                lines.Add($"titleLabel: {SafeReadText(bundleItem.titleLabel) ?? "null"}");
                try { lines.Add($"Stock: {bundleItem.Stock}"); } catch { }
                try
                {
                    var cards = bundleItem.Cards;
                    lines.Add($"Cards: {(cards != null ? cards.Count.ToString() : "null")}");
                }
                catch { }
            }

            // StandardItem fields
            var stdItem = item.TryCast<StandardItem>();
            if (stdItem != null)
            {
                lines.Add($"titleLabel: {SafeReadText(stdItem.titleLabel) ?? "null"}");
                lines.Add($"priceTag: {SafeReadText(stdItem.priceTag) ?? "null"}");
                lines.Add($"caption: {SafeReadText(stdItem.caption) ?? "null"}");
                lines.Add($"limit: {SafeReadText(stdItem.limit) ?? "null"}");
                lines.Add($"isSale: {stdItem.isSale}");
            }

            // Dump all PurchaseButton components
            var purchaseButtons = item.gameObject.GetComponentsInChildren<PurchaseButton>(true);
            if (purchaseButtons != null)
            {
                for (int i = 0; i < purchaseButtons.Count; i++)
                {
                    var btn = purchaseButtons[i];
                    if (btn == null) continue;
                    string btnType = btn.GetIl2CppType()?.Name ?? "Unknown";
                    string btnLabel = SafeReadText(btn.Label) ?? "null";
                    lines.Add($"PurchaseBtn[{i}]: {btnType}, label={btnLabel}, gem={btn.isGemPurchase}");

                    var gemBtn = btn.TryCast<PurchaseButtonGem>();
                    if (gemBtn != null)
                        lines.Add($"  GemPrice: {SafeReadText(gemBtn.GemPrice) ?? "null"}");

                    var saleBtn = btn.TryCast<PurchaseButtonSale>();
                    if (saleBtn != null)
                    {
                        lines.Add($"  RMPrice: {SafeReadText(saleBtn.RMPrice) ?? "null"}");
                        lines.Add($"  BonusSum: {SafeReadText(saleBtn.BonusSum) ?? "null"}");
                    }
                }
            }

            // Child text dump
            lines.Add("--- Child Texts ---");
            var allTexts = item.gameObject.GetComponentsInChildren<Text>(true);
            if (allTexts != null)
            {
                for (int i = 0; i < allTexts.Count; i++)
                {
                    var t = allTexts[i];
                    if (t == null) continue;
                    string tVal = t.text;
                    if (!string.IsNullOrEmpty(tVal) && tVal.Trim().Length > 0)
                    {
                        string goPath = t.gameObject?.name ?? "?";
                        lines.Add($"  [{goPath}]: {tVal.Trim()}");
                    }
                }
            }

            string dump = string.Join("\n", lines);
            DebugLogger.Log(LogCategory.Handler, "Shop", $"ITEM DUMP [{_focusIndex}]:\n{dump}");
            ScreenReader.Say($"Dumped {typeName} to log. {lines.Count} lines.");
        }

        #endregion

        #region Utilities

        private string SafeReadText(Text textComponent)
        {
            try
            {
                if (textComponent == null) return null;
                string text = textComponent.text;
                if (string.IsNullOrEmpty(text)) return null;
                return LabelExtractor.StripRichText(text.Trim());
            }
            catch { return null; }
        }

        private string GetCategoryName(Category category)
        {
            return category switch
            {
                Category.Cards => Loc.Get("shop_category_cards"),
                Category.Structure => Loc.Get("shop_category_structure"),
                Category.Etc => _currentItems.Count > 0 && _currentItems.All(i => GetEventPotion(i, out _) != null)
                    ? Loc.Get("shop_category_event") : Loc.Get("shop_category_etc"),
                Category.Bundle => Loc.Get("shop_category_bundle"),
                Category.DPass => Loc.Get("shop_category_dpass"),
                Category.Accessories => Loc.Get("shop_category_accessories"),
                Category.HomeBg => Loc.Get("shop_category_homebg"),
                _ => "Unknown"
            };
        }

        #endregion
    }
}
