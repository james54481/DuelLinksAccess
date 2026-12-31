using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    /// <summary>
    /// Handles generic game dialogs by finding all interactive elements
    /// in the dialog hierarchy and making them keyboard-navigable.
    /// Up/Down to cycle through items, Left/Right to adjust sliders,
    /// Enter to click buttons, Tab to re-read current item, Space to re-scan.
    /// </summary>
    public partial class DialogHandler
    {
        #region Fields

        private string _lastDialogName = "";
        private int _lastDialogInstanceId = -1;
        private bool _scanned;
        private float _scanDelay;
        private int _scanAttempts;
        private readonly List<DialogItem> _items = new();
        private int _focusIndex;
        private bool _characterSelectionBusy;

        // Text mode: dialog has text but no buttons — Enter/Space dismisses
        private bool _textMode;
        private string _lastDialogText = "";
        private GameObject _dialogRoot;

        /// <summary>
        /// Normalized copy of the most recently announced dialog text, for
        /// cross-handler dedupe: scenario message windows mirror
        /// TutorialDuelMessage content, and ScreenButtonHandler's scenario
        /// poll must not re-announce a line the user just heard from here
        /// (unlock-scene line duplication, 2026-07-16 report).
        /// </summary>
        internal static string LastAnnouncedTextNormalized { get; private set; } = "";

        /// <summary>
        /// Announces dialog text unless the scenario poll already spoke the
        /// same line (scenario lines surface both in the scenario message
        /// window and as TutorialDuelMessage popups; the poll has no scan
        /// delay so it usually speaks first — announcing here again is the
        /// double-speak, 2026-07-17 report). Records the normalized text for
        /// the reverse dedupe direction either way.
        /// </summary>
        private void AnnounceDialogText(string dialogText)
        {
            string normalized = LabelExtractor.NormalizeWhitespace(dialogText);
            bool scenarioBeneath =
                GetTopVc("content")?.gameObject?.name?.Contains("Scenario") == true;

            if (scenarioBeneath && LabelExtractor.NormalizedOverlap(
                    normalized, ScreenButtonHandler.LastScenarioTextNormalized))
            {
                // Still record it so retry scans skip and Tab re-read works.
                LastAnnouncedTextNormalized = normalized;
                MelonLogger.Msg(
                    $"[Dialog] Text (suppressed, scenario already spoke): " +
                    $"{dialogText.Substring(0, Math.Min(200, dialogText.Length))}");
                return;
            }

            ScreenReader.Say(dialogText);
            LastAnnouncedTextNormalized = normalized;
            MelonLogger.Msg($"[Dialog] Text: {dialogText.Substring(0, Math.Min(200, dialogText.Length))}");
        }

        // Passthrough: TutorialArrowPart with no content — let other handlers run
        private bool _passthrough;

        // Which manager the current dialog VC lives in (usually "dialog",
        // but TutorialArrowPart can appear in "content" manager)
        private string _activeManager = "dialog";

        // Post-activation rescan: after clicking a button that may open a
        // stacked dialog, we rescan after a delay to detect the new content
        private float _postActivationRescanDelay = -1f;

        // Tab-aware rescan: after clicking a tab button, force rescan
        // even though VC instanceId doesn't change
        private float _tabRescanDelay = -1f;
        private GameObject _autoDeckFocusTarget;

        #endregion

        #region Types

        private enum ItemType { Button, Slider, Header, Other, Information }

        private class DialogItem
        {
            public GameObject Go;
            public string Label;
            public ItemType Type;
            public Slider SliderComponent; // non-null for sliders
            public GameObject SettingsTarget; // real control; Go remains native action root
            public Action NativeAction; // data-backed controls, independent of recycled cells
            public Func<string> LiveLabel;
            public Func<string> UnavailableReason; // native disabled state, read again at activation
            public bool DeferredActivationLabel; // native checkbox updates after click dispatch
            public Action<int> AdjustChoice;
            public Action ReadDetails;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Called every frame by Main.Update().
        /// Active when GameStateTracker detects a Dialog screen.
        /// </summary>
        public void Update()
        {
            PollDeckTrialRefresh();
            PollCardSearchKeyboard();
            AccessibleTextEditor.Poll();
            if (GameStateTracker.CurrentScreen != GameScreen.Dialog)
            {
                if (_lastDialogName != "")
                {
                    _lastDialogName = "";
                    _lastDialogInstanceId = -1;
                    _scanned = false;
                    _textMode = false;
                    _lastDialogText = "";
                    _dialogRoot = null;
                    _items.Clear();
                    _characterSelectionBusy = false;
                    _postActivationRescanDelay = -1f;
                    _tabRescanDelay = -1f;
                    _passthrough = false;
                    _activeManager = "dialog";
                }
                return;
            }

            string currentName = GameStateTracker.LastViewControllerName;

            // Check if the top VC instance changed (stacked dialog push/pop).
            // Name alone isn't enough — two HtjsonDialogs have the same name.
            int currentInstanceId = GetTopVcInstanceId("dialog");
            bool vcChanged = currentName != _lastDialogName
                || (currentInstanceId != _lastDialogInstanceId && currentInstanceId != -1);

            // New dialog appeared or stacked dialog changed — start delayed scan
            if (vcChanged)
            {
                ClearRoomModeRefresh();
                _deckFilterFocusGo = null;
                _deckFilterFocusRoot = null;
                _lastDialogName = currentName;
                _lastDialogInstanceId = currentInstanceId;
                _scanned = false;
                _textMode = false;
                _lastDialogText = "";
                _scanDelay = 2.0f;
                _scanAttempts = 0;
                _postActivationRescanDelay = -1f;
                _tabRescanDelay = -1f;
                _passthrough = false;
                GameStateTracker.SkipTutorialArrowPart = false;
                // TutorialArrowPart is an overlay — scan fast and don't
                // announce "Dialog" (it will be dismissed to expose the
                // real dialog below, which gets its own announcement).
                if (currentName == "TutorialArrowPart")
                {
                    _scanDelay = 0.3f;
                }
                else if (OpeningDominationSupport(currentName))
                {
                    _scanDelay = 0.8f;
                }
                else if (!DuelEventAnnouncer.InDuel)
                {
                    ScreenReader.Say(Loc.Get("screen_dialog"));
                }
            }

            PollSettingsPage();

            // Post-activation rescan: after clicking a button, check if a new
            // dialog was pushed on top (e.g. Privacy Notice opens policy viewer)
            if (_postActivationRescanDelay >= 0f)
            {
                _postActivationRescanDelay -= Time.deltaTime;
                if (_postActivationRescanDelay <= 0f)
                {
                    _postActivationRescanDelay = -1f;
                    int newId = GetTopVcInstanceId("dialog");
                    if (newId != _lastDialogInstanceId && newId != -1)
                    {
                        MelonLogger.Msg("[Dialog] Post-activation: stacked dialog detected, rescanning");
                        _lastDialogInstanceId = newId;
                        _scanned = false;
                        _scanDelay = 0.5f;
                        _scanAttempts = 0;
                    }
                }
            }

            PollEventDetailTabs();
            PollDominationRewards();
            PollAutoDeckConditions();
            PollAutoDeckSeed();
            if (PollDeckAccessoryTab()) return;

            // Tab-aware rescan: after clicking a tab button, rescan content
            // even though the VC instanceId hasn't changed
            if (_tabRescanDelay >= 0f)
            {
                _tabRescanDelay -= Time.deltaTime;
                if (_tabRescanDelay <= 0f)
                {
                    _tabRescanDelay = -1f;
                    MelonLogger.Msg("[Dialog] Tab rescan: refreshing content");
                    _scanned = false;
                    _scanDelay = 0.1f;
                    _scanAttempts = 0;
                }
            }

            if (!_scanned)
            {
                _scanDelay -= Time.deltaTime;
                if (_scanDelay <= 0f)
                {
                    _scanAttempts++;
                    ScanDialog();

                    // TutorialArrowPart with no content: skip retries entirely.
                    // These never have scannable items — retrying wastes 6 seconds.
                    // Pass through immediately so the orphan handler can dismiss it.
                    bool isTutorialArrowEmpty = _items.Count == 0 && !_textMode && IsTutorialArrowOnTop();

                    bool shouldRetry = LateContentRetryPolicy.ShouldRetry(
                        _items.Count, _textMode, isTutorialArrowEmpty);
                    if (shouldRetry)
                    {
                        _scanDelay = LateContentRetryPolicy.GetDelay(
                            _scanAttempts, 2.0f, 5.0f);
                        if (_scanAttempts <= 3)
                        {
                            MelonLogger.Msg(
                                $"[Dialog] No dialog items found, retrying in {_scanDelay}s (attempt {_scanAttempts})");
                        }
                    }
                    else
                    {
                        _scanned = true;

                        if (isTutorialArrowEmpty)
                        {
                            MelonLogger.Msg("[Dialog] TutorialArrowPart has no content, passing through immediately");
                            _passthrough = true;
                            // Tell GameStateTracker to skip this arrow so the screen
                            // reclassifies from Dialog to the content VC (e.g. Home).
                            // ForceReevaluate resets the debounce so the change applies
                            // on the next frame instead of waiting 150ms.
                            GameStateTracker.SkipTutorialArrowPart = true;
                            GameStateTracker.ForceReevaluate();
                        }
                    }
                }
            }

            ProcessInput();
        }

        /// <summary>
        /// Whether a dialog is currently being handled.
        /// </summary>
        public bool IsActive =>
            GameStateTracker.CurrentScreen == GameScreen.Dialog
            && !_passthrough;

        #endregion

        #region Scanning

        private void ScanDialog(bool focusNameConfirmation = false)
        {
            _compactClaimButton = null;
            _items.Clear();
            _focusIndex = 0;

            try
            {
                // Find the TOP dialog VC — scan only the active dialog, not
                // the entire manager (which may contain multiple stacked dialogs).
                // TutorialArrowPart can appear in "content" manager instead of "dialog".
                GameObject dialogRoot = GetTopVcRoot("dialog");
                _activeManager = "dialog";
                if (dialogRoot == null)
                {
                    var contentRoot = GetTopVcRoot("content");
                    if (contentRoot != null &&
                        (contentRoot.name == "TutorialArrow" || contentRoot.name == "TutorialArrowPart"))
                    {
                        dialogRoot = contentRoot;
                        _activeManager = "content";
                    }
                }
                if (dialogRoot == null)
                {
                    if (DiagnosticPolicy.ShouldCollect(Main.DebugMode))
                        MelonLogger.Msg("[Dialog] No top dialog VC found");
                    return;
                }

                if (DiagnosticPolicy.ShouldCollect(Main.DebugMode))
                {
                    MelonLogger.Msg($"[Dialog] Scanning dialog root: {dialogRoot.name}");
                    LogDialogVcType(dialogRoot.name);
                    DumpDialogDiagnostics(dialogRoot);
                }

                // Read and announce dialog text first (Say to interrupt "Dialog" announcement).
                // Skip re-announcing identical text on retry scans.
                bool reportRoomModeSelection = _roomModeRefreshRoot == dialogRoot;
                bool reportFilterSelection = _deckFilterFocusRoot == dialogRoot && _deckFilterFocusGo != null;
                bool reportIconSelection = _playerIconRefreshRoot == dialogRoot;
                bool reportDeckAccessoryTab = _deckAccessoryTabRefreshRoot == dialogRoot;
                _playerIconRefreshRoot = null;
                string dialogText = dialogRoot.GetComponent<Il2CppYgomGame.Deck.DrawTestViewController>() != null
                    ? Loc.Get("deck_trial_help") : ReadDialogText(dialogRoot);
                dialogText = DeckCopySpeech.Confirmation(GetTopVcRoot("content"), dialogText);
                var storeGiftKind = StoreGiftPolicy.Identify(GetTopVcRoot("content")?.name, dialogRoot.name, dialogText);
                var lotteryDialogTitle = LotteryDialogTitle(dialogRoot, dialogText);
                bool legacyMissionReceipt = SetLegacyMissionReceipt(dialogRoot, dialogText);
                bool roomSearchFilter = IsRoomSearchFilter(dialogRoot);
                bool roomSearchInfo = IsRoomSearchInfo(dialogRoot);
                if (roomSearchFilter) dialogText = Loc.Get("room_search_filterhelp");
                if (roomSearchInfo) dialogText = Loc.Get("room_search_infohelp");
                var roomModeRows = ReadRoomModeRows(dialogRoot);
                if (roomModeRows != null) dialogText = Loc.Get("room_mode_help");
                var roomPicker = ReadRoomPicker(dialogRoot);
                if (roomPicker != null) dialogText = Loc.Get("room_picker_help", roomPicker.Title);
                var deckAccessoryPicker = GetDeckAccessoryPicker(dialogRoot);
                if (deckAccessoryPicker != null) dialogText = deckAccessoryPicker.title?.text ?? "";
                bool styleMissionDialog = false;
                // Preserve the full text for Tab while giving the mission list its own short opening.
                if (dialogRoot.name == "HtjsonDialog")
                    styleMissionDialog = dialogRoot.GetComponentsInChildren<Selectable>(false)
                        .Any(control => control != null && StyleMissionRowPath(control.gameObject, dialogRoot) != null);
                var supportMap = GetTopVcRoot("content");
                var supportBody = DominationMapPolicy.Page(supportMap?.name) ? ReadDominationSupport(dialogRoot) : null;
                bool dominationRewards = IsDominationRewards(dialogRoot);
                if (dominationRewards) dialogText = Loc.Get("domination_rewards_help");

                if (StoreGiftPolicy.IsCrystalPurchaseConfirmation(GetTopVcRoot("content")?.name, dialogRoot.name, dialogText))
                    dialogText = Loc.Get("store_steam_payment_warning") + " " + dialogText;
                if (supportBody == null && !dominationRewards && !reportRoomModeSelection && !styleMissionDialog && !reportFilterSelection && !reportIconSelection && !reportDeckAccessoryTab && dialogRoot.name != "AutoDeckDialog" && !IsGameHelpPage(dialogRoot) && !HasEventDetailTabs(dialogRoot) && !IsEventGachaRewardList(dialogRoot) && !IsEventGachaReceipt(dialogRoot) && FindSettings(dialogRoot) == null && !string.IsNullOrEmpty(dialogText) && dialogText != _lastDialogText)
                {
                    AnnounceDialogText(lotteryDialogTitle != null ? Loc.Get("store_gift_browse", lotteryDialogTitle) : storeGiftKind != StoreGiftKind.None ? Loc.Get("store_gift_browse", StoreGiftPolicy.Title(storeGiftKind)) : IsShopIntroduction(dialogRoot) ? Loc.Get("shop_intro_help") : dialogText);
                }

                // Find sliders in the dialog hierarchy (including inactive — just loaded)
                FindSliders(dialogRoot);

                // Find clickable buttons in the dialog hierarchy
                FindButtons(dialogRoot);
                if (supportBody != null && _items.Count == 1 && _items[0].Type == ItemType.Button
                    && (_items[0].Label == "關閉" || _items[0].Label == "Close"))
                {
                    ConfirmDominationSupport(supportMap);
                    _dialogRoot = dialogRoot;
                    var supportSpeech = Loc.Get("domination_support_help", supportBody);
                    _textMode = false;
                    if (_lastDialogText != supportSpeech) AnnounceDialogText(supportSpeech);
                    _lastDialogText = supportSpeech;
                    return;
                }
                if (supportBody != null && dialogText != _lastDialogText)
                    AnnounceDialogText(dialogText); // Preserve generic handling if the native controls changed.
                AddRouletteDifficultyButtons(dialogRoot);

                AddPurchaseControls(dialogRoot);
                AddExTraderEntries(dialogRoot);
                AddOpenPackControl(dialogRoot);

                // Find section headers (e.g. "Character Unlock Missions", "Stage Missions")
                // and insert them in DOM order among the button items
                FindCategoryHeaders(dialogRoot);

                // Character list / filter dialog: replace the bare "LV: 23"
                // cell labels with character names resolved from the VC's data
                ApplyCharaFilterLabels(dialogRoot);
                ApplyTutorialCharacterChoices(dialogRoot);

                // Deck accessory dialogs (sleeve / mat / ace card): name the
                // image-only grid cells and preview buttons from the VC data
                if (deckAccessoryPicker == null || !ApplyDeckAccessoryPicker(deckAccessoryPicker))
                    ApplyAccessoryLabels(dialogRoot);

                // Auto Deck Build dialog: name the All/Rest/skill toggles with
                // their current selected state and the deck-size/advanced
                // controls from the VC's own live data
                ApplyAutoDeckLabels(dialogRoot);
                ApplyAutoDeckSizePicker(dialogRoot);
                ApplyAutoDeckSeed(dialogRoot);
                ApplyDeckFilterLabels(dialogRoot);
                ApplyCardSearchInput(dialogRoot);
                ApplyNativeDeckMenu(dialogRoot);
                ApplyDeckTrial(dialogRoot);
                ApplySettingsItems(dialogRoot);
                ApplyTitleDisplaySettings(dialogRoot);
                ApplyGuideBingoTabs(dialogRoot);
                ApplyTimezonePickerLabels(dialogText);
                ApplyDownloadSettingsItems(dialogRoot);

                // If top VC has nothing (empty overlay like TutorialArrowPart),
                // dismiss it or pass through so other handlers can run
                if (_items.Count == 0 && string.IsNullOrEmpty(dialogText))
                {
                    if (IsTutorialArrowOnTop())
                    {
                        // If a real dialog VC sits below the overlay in the dialog
                        // manager, dismiss the overlay so that dialog becomes
                        // accessible. Only for dialog manager — content-manager
                        // arrows (Duel Trials quiz banners) must not be touched.
                        if (_activeManager == "dialog" && HasDialogBeneathArrow())
                        {
                            MelonLogger.Msg("[Dialog] TutorialArrow overlay over real dialog — dismissing");
                            DismissTutorialArrowOverlay();
                        }
                        // Standalone arrow (nothing below) or content manager:
                        // passthrough logic in Update() handles it.
                        return;
                    }

                    var managerRoot = GetManagerRoot("dialog");
                    if (managerRoot != null && managerRoot != dialogRoot)
                    {
                        MelonLogger.Msg($"[Dialog] Top VC empty, falling back to manager root");
                        dialogRoot = managerRoot;

                        dialogText = ReadDialogText(dialogRoot);
                        if (!string.IsNullOrEmpty(dialogText) && dialogText != _lastDialogText)
                        {
                            AnnounceDialogText(dialogText);
                        }

                        FindSliders(dialogRoot);
                        FindButtons(dialogRoot);
                        FindCategoryHeaders(dialogRoot);
                    }
                }

                // Collapse duplicate Htjson list rows (missions, reward lists)
                // and give their Info buttons row context before reporting.
                if (_settingsVc == null) TidyHtjsonListItems();
                AddEventGachaRewardList(dialogRoot);
                AddEventGachaReceipt(dialogRoot);
                if (dominationRewards) ApplyDominationRewards(dialogRoot);
                ApplyFriendReplayLabel(dialogRoot, dialogText);
                ApplyBoostItemLabels(dialogRoot);
                if (styleMissionDialog) styleMissionDialog = ApplyStyleMissionRows(dialogRoot);
                if (!styleMissionDialog) ApplyChronicleItemLabels(dialogRoot);
                AddSkillCostRows(dialogRoot);
                ApplyEventCharacterChoices(dialogRoot);
                TidyTextLanguagePicker(dialogRoot);
                ApplyCharacterSeriesLabels(dialogRoot);
                ApplyRoomPicker(roomPicker);
                ApplyRoomModeRows(dialogRoot, roomModeRows);
                ApplyRoomSearchDialog(dialogRoot);
                TidyGateSwitchItems(dialogRoot);
                TidyGateRewardRateItems(dialogRoot);
                ApplyGameHelp(dialogRoot);
                ApplyShopIntroduction(dialogRoot);
                ApplyStoreGiftDialog(dialogRoot, storeGiftKind, dialogText);
                ApplyAnniversaryLotteryDialog(dialogRoot, lotteryDialogTitle, dialogText);
                if (!legacyMissionReceipt && TryApplyBulkClaimReward(dialogRoot, dialogText)) return;
                // Scrollbars and their handles are not separate keyboard
                // destinations. Keep the native scroll view and real sliders.
                _items.RemoveAll(item => item.Go != null
                    && (item.Go.GetComponentInParent<Scrollbar>() != null || item.Go.name == "Scrollbar"));
                if (IsPlayerNameDialog(dialogRoot)
                    || (dialogText.Contains("死亡導遊", StringComparison.Ordinal)
                        && dialogText.Contains("賓果", StringComparison.Ordinal)))
                    _items.RemoveAll(item => item.Go != null && item.Go.name == "Scrollbar");
                if (dialogText?.Contains("已領取道具", StringComparison.Ordinal) == true
                    && _items.Any(item => item.Type == ItemType.Button && item.Label == "確定"))
                    _items.RemoveAll(item => item.Go != null && item.Go.name == "Icon"
                        && item.Label == "×2" && item.Go.transform.parent?.parent?.name == "ButtonSet");

                if (_items.Count > 0)
                    _items.RemoveAll(item => item.Go != null && LabelExtractor.IsSkillReceiptIcon(item.Go));

                if (!legacyMissionReceipt && TryCompactClaimReward(dialogRoot)) return;

                MelonLogger.Msg($"[Dialog] Found {_items.Count} interactive items");

                _dialogRoot = dialogRoot;
                if (_autoSeedFocus != null && dialogRoot.GetComponent<Il2CppYgomGame.Deck.SelCardDialogViewController>() != null)
                {
                    int seedFocus = _items.FindIndex(i => i.SettingsTarget == _autoSeedFocus);
                    _autoSeedFocus = null;
                    if (seedFocus >= 0) { _focusIndex = seedFocus; _textMode = false; _lastDialogText = dialogText; AnnounceCurrentItem(); return; }
                }
                if (_autoDeckFocusTarget != null && dialogRoot.GetComponent<Il2CppYgomGame.Deck.AutoDeckDialogViewController>() != null)
                {
                    int autoFocus = _items.FindIndex(i => i.SettingsTarget == _autoDeckFocusTarget || i.Go == _autoDeckFocusTarget
                        || (i.SettingsTarget != null && IsSameOrRelated(i.SettingsTarget.transform, _autoDeckFocusTarget.transform)));
                    _autoDeckFocusTarget = null;
                    if (autoFocus >= 0) { _focusIndex = autoFocus; _textMode = false; _lastDialogText = dialogText; AnnounceCurrentItem(); return; }
                }
                if (_helpFocusTarget != null && IsGameHelpPage(dialogRoot))
                {
                    int helpFocus = _items.FindIndex(i => i.SettingsTarget == _helpFocusTarget || i.Go == _helpFocusTarget);
                    _helpFocusTarget = null;
                    if (helpFocus >= 0) { _focusIndex = helpFocus; _textMode = false; _lastDialogText = dialogText; AnnounceCurrentItem(); return; }
                }
                if (reportFilterSelection && _items.Count > 0)
                {
                    int focus = _items.FindIndex(it => it.Go == _deckFilterFocusGo);
                    _deckFilterFocusGo = null;
                    _deckFilterFocusRoot = null;
                    _textMode = false;
                    _lastDialogText = dialogText;
                    if (focus >= 0) _focusIndex = focus;
                    AnnounceCurrentItem();
                    return;
                }
                if (reportRoomModeSelection && RestoreRoomModeFocus(dialogRoot)) return;
                if (reportDeckAccessoryTab)
                {
                    _deckAccessoryTabRefreshRoot = null;
                    _textMode = false;
                    _lastDialogText = dialogText;
                    if (_focusIndex >= 0 && _focusIndex < _items.Count)
                    {
                        var focused = _items[_focusIndex];
                        string label = focused.LiveLabel?.Invoke() ?? focused.Label;
                        ScreenReader.Say(string.IsNullOrWhiteSpace(_deckAccessoryTabFeedback) ? label
                            : label + "。 " + _deckAccessoryTabFeedback);
                    }
                    _deckAccessoryTabFeedback = null;
                    return;
                }
                if (reportIconSelection && _items.Count > 0)
                {
                    _textMode = false;
                    _lastDialogText = dialogText;
                    ScreenReader.Say(_items[_focusIndex].Label);
                    return;
                }


                // If dialog has tabs, announce the active tab name
                string activeTabName = _settingsVc == null && deckAccessoryPicker == null ? GetActiveTabName(dialogRoot) : null;
                if (activeTabName != null)
                    ScreenReader.SayQueued(IsDeckFilter(dialogRoot) ? Loc.Get("deck_filter_tab", activeTabName) : activeTabName + " tab");

                // Debug: dump non-button text elements and datapaths to discover
                // category headers and mission data structure
                if (Main.DebugMode && activeTabName != null)
                    DumpCategoryStructure(dialogRoot);

                if (_items.Count > 0)
                {
                    _textMode = false;
                    if (styleMissionDialog)
                        ScreenReader.Say(Loc.Get("style_mission_help"));
                    else
                        ScreenReader.SayQueued(Loc.Get(deckAccessoryPicker != null ? "deck_accessory_help" : "dialog_buttons", _items.Count));
                    if (focusNameConfirmation)
                    {
                        int confirm = _items.FindIndex(item => item.Type == ItemType.Button
                            && PlayerNameDialogPolicy.IsConfirmation(item.Label));
                        if (confirm >= 0) _focusIndex = confirm;
                    }
                    AnnounceCurrentItem(queued: true);
                }
                else if (!string.IsNullOrEmpty(dialogText))
                {
                    // Text found but no buttons — enter text mode
                    _textMode = true;
                    _lastDialogText = dialogText;
                    ScreenReader.SayQueued(Loc.Get("dialog_text_mode"));
                }
                else
                {
                    ScreenReader.SayQueued(Loc.Get("dialog_no_buttons"));
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] ScanDialog error: {ex.Message}");
            }
        }

        /// <summary>
        /// Dumps diagnostic info for the dialog: toggles, button states, special VCs.
        /// Helps debug cases where buttons appear but don't respond (e.g. Privacy Notice).
        /// </summary>
        /// <summary>
        /// Debug: dumps text elements and HtjsonNode datapaths to discover
        /// mission category headers and grouping structure.
        /// </summary>
        private void ApplyFriendReplayLabel(GameObject root, string dialogText)
        {
            // Only the friend-info popup; retain the actual native replay button/action.
            if (dialogText == null || !dialogText.Contains("好友資訊", StringComparison.Ordinal)
                || !_items.Any(item => item.Label == "刪除好友")) return;
            foreach (var item in _items)
            {
                if (item.Type != ItemType.Button || item.Label != "重溫") continue;
                string mode = null;
                foreach (var image in root.GetComponentsInChildren<Image>(false))
                {
                    string sprite = image.sprite?.name;
                    string candidate = sprite switch
                    {
                        "GUI_T_RuleIcon1_1" or "GUI_T_RuleIcon3_1" => Loc.Get("profile_speed"),
                        "GUI_T_RuleIcon3_2" => Loc.Get("profile_rush"),
                        _ => null
                    };
                    if (candidate == null) continue;
                    if (mode != null && mode != candidate) { mode = null; break; }
                    mode = candidate;
                }
                item.Label = mode == null ? Loc.Get("friend_favorite_replay")
                    : Loc.Get("friend_favorite_replay_mode", mode);
            }
        }

        private void DumpCategoryStructure(GameObject root)
        {
            try
            {
                MelonLogger.Msg("[Dialog][CatDump] === Category Structure Dump ===");

                // Dump all active Text elements with their hierarchy paths
                var texts = root.GetComponentsInChildren<Text>(true);
                if (texts != null)
                {
                    foreach (var text in texts)
                    {
                        if (text == null || text.gameObject == null) continue;
                        if (!text.gameObject.activeInHierarchy) continue;
                        string val = LabelExtractor.StripRichText(text.text);
                        if (string.IsNullOrWhiteSpace(val) || val.Length < 2) continue;
                        if (val.All(char.IsDigit)) continue;

                        // Check if this text element is part of a Selectable (button)
                        var selectable = text.GetComponentInParent<Selectable>();
                        string kind = selectable != null ? "BTN-TEXT" : "LABEL";

                        MelonLogger.Msg($"[Dialog][CatDump] [{kind}] \"{val}\" path={GetGameObjectPath(text.gameObject)}");
                    }
                }

                // Dump HtjsonNode datapaths from scanned items
                foreach (var item in _items)
                {
                    if (item.Go == null) continue;
                    try
                    {
                        var current = item.Go.transform;
                        int depth = 0;
                        while (current != null && depth < 3)
                        {
                            var node = current.GetComponent<Il2CppYgomSystem.Htjson.HtjsonNode>();
                            if (node != null && node.replaceParam != null)
                            {
                                Il2CppSystem.Object dpVal;
                                if (node.replaceParam.TryGetValue("%datapath%", out dpVal) && dpVal != null)
                                {
                                    MelonLogger.Msg($"[Dialog][CatDump] DATAPATH \"{item.Label}\" -> {dpVal}");
                                    break;
                                }
                            }
                            current = current.parent;
                            depth++;
                        }
                    }
                    catch { }
                }

                MelonLogger.Msg("[Dialog][CatDump] === End Dump ===");
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog][CatDump] Error: {ex.Message}");
            }
        }

        private void DumpDialogDiagnostics(GameObject root)
        {
            try
            {
                // Check for PolicySettingsDialogViewController anywhere in the hierarchy
                var policyVc = root.GetComponentInChildren<Il2CppYgomGame.Settings.PolicySettingsDialogViewController>(true);
                if (policyVc != null)
                {
                    MelonLogger.Msg($"[Dialog][Diag] PolicySettingsDialogVC FOUND");
                    MelonLogger.Msg($"[Dialog][Diag]   optionCheck GO: {(policyVc.optionCheck != null ? policyVc.optionCheck.name : "null")}");
                    MelonLogger.Msg($"[Dialog][Diag]   optionDesc GO: {(policyVc.optionDesc != null ? policyVc.optionDesc.name : "null")}");
                    if (policyVc.optionCheck != null)
                    {
                        var toggle = policyVc.optionCheck.GetComponent<Toggle>();
                        if (toggle != null)
                            MelonLogger.Msg($"[Dialog][Diag]   optionCheck Toggle: isOn={toggle.isOn}, interactable={toggle.interactable}");
                        else
                            MelonLogger.Msg($"[Dialog][Diag]   optionCheck has no Toggle component");
                    }
                }

                // Also check the manager root (PolicyVC may not be on top VC)
                var managerRoot = GetManagerRoot("dialog");
                if (managerRoot != null && managerRoot != root)
                {
                    var policyVc2 = managerRoot.GetComponentInChildren<Il2CppYgomGame.Settings.PolicySettingsDialogViewController>(true);
                    if (policyVc2 != null && policyVc2 != policyVc)
                        MelonLogger.Msg($"[Dialog][Diag] PolicySettingsDialogVC found on manager root (not top VC)");
                }

                // Dump all Toggles in the dialog
                var toggles = root.GetComponentsInChildren<Toggle>(true);
                if (toggles != null && toggles.Length > 0)
                {
                    MelonLogger.Msg($"[Dialog][Diag] Found {toggles.Length} Toggle(s):");
                    foreach (var t in toggles)
                    {
                        if (t == null) continue;
                        MelonLogger.Msg($"[Dialog][Diag]   Toggle: {t.gameObject.name} isOn={t.isOn} interactable={t.interactable} path={GetGameObjectPath(t.gameObject)}");
                    }
                }

                // Dump all Buttons with their interactable state
                var buttons = root.GetComponentsInChildren<Button>(true);
                if (buttons != null && buttons.Length > 0)
                {
                    MelonLogger.Msg($"[Dialog][Diag] Found {buttons.Length} Button(s):");
                    foreach (var b in buttons)
                    {
                        if (b == null) continue;
                        string label = LabelExtractor.GetLabel(b.gameObject);
                        MelonLogger.Msg($"[Dialog][Diag]   Button: \"{label}\" ({b.gameObject.name}) interactable={b.interactable} path={GetGameObjectPath(b.gameObject)}");
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog][Diag] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Reads all text content from the dialog hierarchy.
        /// </summary>
        private string ReadDialogText(GameObject root)
            => AccessibleUiText.Read(root);

        /// <summary>
        /// Scans for category/section headers (Text inside "div" parent) and
        /// inserts them into _items in DOM order relative to existing items.
        /// Called after FindButtons so headers interleave correctly with content.
        /// </summary>
        private void FindCategoryHeaders(GameObject root)
        {
            try
            {
                var texts = root.GetComponentsInChildren<Text>(true);
                if (texts == null || texts.Length == 0) return;

                // Collect header candidates
                var headers = new List<DialogItem>();
                var processed = new HashSet<GameObject>();
                foreach (var item in _items)
                    processed.Add(item.Go);

                foreach (var text in texts)
                {
                    if (text == null || text.gameObject == null) continue;
                    if (!text.gameObject.activeInHierarchy) continue;

                    var go = text.gameObject;
                    if (processed.Contains(go)) continue;

                    // Category header pattern: GO named "text" inside "div" parent
                    if (go.name != "text") continue;
                    if (go.transform.parent == null || go.transform.parent.name != "div") continue;

                    string headerText = LabelExtractor.StripRichText(text.text);
                    if (string.IsNullOrEmpty(headerText) || headerText.Length < 3) continue;
                    if (LabelExtractor.IsPlaceholderText(headerText)) continue;

                    processed.Add(go);
                    headers.Add(new DialogItem
                    {
                        Go = go,
                        Label = headerText,
                        Type = ItemType.Header
                    });
                    MelonLogger.Msg($"[Dialog] Header: \"{headerText}\" path={GetGameObjectPath(go)}");
                }

                if (headers.Count == 0) return;

                // Build DOM order index: map each GO to its depth-first position
                var allTransforms = root.GetComponentsInChildren<Transform>(true);
                var domIndex = new Dictionary<GameObject, int>();
                for (int i = 0; i < allTransforms.Length; i++)
                {
                    if (allTransforms[i] != null && allTransforms[i].gameObject != null)
                        domIndex[allTransforms[i].gameObject] = i;
                }

                // Insert headers at correct positions among existing items
                foreach (var header in headers)
                {
                    int headerIdx;
                    if (!domIndex.TryGetValue(header.Go, out headerIdx))
                    {
                        _items.Add(header);
                        continue;
                    }

                    // Find the first existing item that comes AFTER this header in DOM
                    int insertAt = _items.Count;
                    for (int i = 0; i < _items.Count; i++)
                    {
                        int itemIdx;
                        if (domIndex.TryGetValue(_items[i].Go, out itemIdx) && itemIdx > headerIdx)
                        {
                            insertAt = i;
                            break;
                        }
                    }
                    _items.Insert(insertAt, header);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] FindCategoryHeaders error: {ex.Message}");
            }
        }

        private void FindSliders(GameObject root)
        {
            try
            {
                var sliders = root.GetComponentsInChildren<Slider>(true);
                if (sliders == null) return;

                foreach (var slider in sliders)
                {
                    if (slider == null) continue;
                    var go = slider.gameObject;
                    if (go == null || !go.activeInHierarchy) continue;

                    string label = LabelExtractor.GetSliderLabel(slider);
                    _items.Add(new DialogItem
                    {
                        Go = go,
                        Label = label,
                        Type = ItemType.Slider,
                        SliderComponent = slider
                    });

                    MelonLogger.Msg($"[Dialog] Slider: \"{label}\" value={slider.value} min={slider.minValue} max={slider.maxValue} wholeNumbers={slider.wholeNumbers}");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] FindSliders error: {ex.Message}");
            }
        }

        private void AddPurchaseControls(GameObject root)
        {
            foreach (var button in PurchaseAccessibility.Find(root))
            {
                _items.RemoveAll(i => i.Go == button.gameObject
                    || i.Go.transform.IsChildOf(button.transform));
                _items.Add(new DialogItem { Go = button.gameObject, Label = PurchaseAccessibility.Label(button), Type = ItemType.Button });
            }
        }

        private void FindButtons(GameObject root)
        {
            try
            {
                // Find all Graphics with raycastTarget in dialog hierarchy
                var graphics = root.GetComponentsInChildren<Graphic>(true);
                if (graphics == null) return;

                // Track which GOs we've already processed
                var processed = new HashSet<GameObject>();
                foreach (var item in _items)
                    processed.Add(item.Go);

                foreach (var graphic in graphics)
                {
                    if (graphic == null) continue;
                    if (!graphic.raycastTarget) continue;

                    var go = graphic.gameObject;
                    if (go == null || !go.activeInHierarchy) continue;
                    if (processed.Contains(go)) continue;

                    // Skip non-interactive elements (backgrounds, layouts, masks)
                    string goName = go.name.ToLower();
                    if (goName == "vl" || goName == "hl" || goName == "background"
                        || goName == "mask" || goName == "fillbg" || goName == "fill"
                        || goName == "fillmask" || goName == "handle"
                        || goName == "handleslidearea" || goName == "fillarea"
                        || goName == "slidingarea" || goName == "frame"
                        || goName == "bgcover" || goName == "titleset")
                        continue;

                    // Skip slider sub-elements (already handled as Slider)
                    if (IsChildOfSlider(go, root)) continue;

                    // Must look like a button — has a Selectable, or has "btn"/"button" in name,
                    // or is an Image with text children
                    bool isButton = false;
                    string label = null;

                    var selectable = go.GetComponent<Selectable>();
                    bool nameLooksInteractive = goName.Contains("btn")
                        || goName.Contains("button")
                        || goName.Contains("close")
                        || goName.Contains("ok");
                    bool selectedTab = false;
                    try
                    {
                        selectedTab = selectable != null
                            && !selectable.interactable
                            && IsTabButton(go);
                    }
                    catch { }
                    isButton = DialogControlPolicy.ShouldInclude(
                        selectable != null,
                        selectable?.interactable == true,
                        nameLooksInteractive,
                        selectedTab);
                    if (isButton) label = LabelExtractor.GetLabel(go);

                    if (!isButton) continue;
                    if (string.IsNullOrEmpty(label)) label = go.name;

                    processed.Add(go);

                    // Annotate tab buttons so users can distinguish tabs from content
                    try
                    {
                        if (IsTabButton(go))
                        {
                            var sel = go.GetComponent<Selectable>();
                            label += (sel != null && !sel.interactable) ? ", selected tab" : ", tab";
                        }
                    }
                    catch { }

                    _items.Add(new DialogItem
                    {
                        Go = go,
                        Label = label,
                        Type = ItemType.Button
                    });

                    // Per-item log is diagnostic only. Guard it (and the path
                    // walk it needs) behind debug mode — a long list like the
                    // World missions tab otherwise pays hundreds of synchronous
                    // disk writes per scan, which stalls the populate.
                    if (Main.DebugMode)
                        MelonLogger.Msg($"[Dialog] Button: \"{label}\" ({go.name}) path={GetGameObjectPath(go)}");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] FindButtons error: {ex.Message}");
            }
        }

        /// <summary>
        /// Htjson list rows (missions, reward lists) render each entry as three
        /// overlapping interactive elements: a TextArea (the readable,
        /// actionable row — activating it already invokes the sibling
        /// ButtonSet), its sibling ButtonSet (same label and action), and a
        /// child "Info" button (the "i" icon that opens details about that
        /// row's subject). Left as-is this triples the nav stops per row (the
        /// World missions tab reached ~210 items this way) and leaves every
        /// Info button announced as a bare, context-free "Info".
        ///
        /// This drops each ButtonSet whose TextArea sibling is present (a pure
        /// duplicate — zero loss, activation still works) and relabels each
        /// Info button with the row it belongs to, so it stays reachable but
        /// self-describing ("&lt;mission&gt;, more info"). Standalone ButtonSets
        /// (no paired TextArea, e.g. an "OK" button) and orphan Info buttons
        /// are left untouched.
        /// </summary>
        private void TidyHtjsonListItems()
        {
            try
            {
                if (_items.Count == 0) return;

                // Map each kept TextArea row to its label. A ButtonSet under the
                // same parent is that row's duplicate actuator; an Info button
                // nested under the TextArea belongs to that same row.
                var textAreaParents = new HashSet<Transform>();
                var rowLabelByTextArea = new Dictionary<Transform, string>();
                foreach (var item in _items)
                {
                    if (item.Go == null || item.Type == ItemType.Header) continue;
                    if (item.Go.name != "TextArea") continue;
                    var t = item.Go.transform;
                    var p = t.parent;
                    if (p != null) textAreaParents.Add(p);
                    rowLabelByTextArea[t] = item.Label;
                }
                if (textAreaParents.Count == 0) return;

                int before = _items.Count;
                _items.RemoveAll(it =>
                {
                    if (it.Go == null || it.Type == ItemType.Header) return false;
                    if (it.Go.name != "ButtonSet") return false;
                    var p = it.Go.transform.parent;
                    return p != null && textAreaParents.Contains(p);
                });

                int removed = before - _items.Count;
                if (removed > 0)
                    MelonLogger.Msg($"[Dialog] Collapsed {removed} duplicate ButtonSet row(s)");

                // Relabel Info buttons with their owning row's text.
                int relabeled = 0;
                foreach (var it in _items)
                {
                    if (it.Go == null || it.Type == ItemType.Header) continue;
                    if (it.Go.name != "InfoButton") continue;

                    // Walk up to the ancestor TextArea that owns this Info icon.
                    string rowLabel = null;
                    var cur = it.Go.transform.parent;
                    for (int d = 0; d < 5 && cur != null; d++, cur = cur.parent)
                    {
                        if (rowLabelByTextArea.TryGetValue(cur, out var lbl))
                        {
                            rowLabel = lbl;
                            break;
                        }
                    }
                    if (string.IsNullOrEmpty(rowLabel)) continue;

                    it.Label = Loc.Get("dialog_row_info", rowLabel);
                    relabeled++;
                }
                if (relabeled > 0)
                    MelonLogger.Msg($"[Dialog] Labeled {relabeled} Info button(s) with row context");
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] TidyHtjsonListItems error: {ex.Message}");
            }
        }

        /// <summary>
        /// Character list / filter dialog (CharaFilterDialogViewController):
        /// the grid cells carry no text except a small "LV: n" label, so the
        /// generic scan announces levels only (v10.9.0 user report,
        /// 2026-07-10). Resolve each cell's character id from the VC's own
        /// data (activeSeries ordering, then the per-series cid list) and
        /// relabel the cell items "name, LV: n". Trailing cells beyond the
        /// data are empty grid fillers and get removed.
        /// </summary>
        private void ApplyCharaFilterLabels(GameObject dialogRoot)
        {
            try
            {
                var vc = dialogRoot.GetComponent<
                    Il2CppYgomGame.Menu.CharaFilterDialogViewController>();
                if (vc == null) return;

                if (vc.isCharaSelect || vc.isGate)
                {
                    BuildCharacterChoices(vc, dialogRoot);
                    return;
                }

                // Flatten the dialog's chara data in display order.
                var cids = new List<int>();
                var actives = vc.activeSeries;
                var charas = vc.charas;
                if (actives == null || charas == null) return;
                for (int i = 0; i < actives.Count; i++)
                {
                    if (charas.TryGetValue(actives[i], out var list) && list != null)
                    {
                        for (int j = 0; j < list.Count; j++)
                            cids.Add(list[j]);
                    }
                }
                if (cids.Count == 0) return;

                // Rows sit under contentRoot in sibling order; each row's
                // buttons[] are the cells, filled left to right.
                var content = vc.contentRoot;
                if (content == null) return;

                var rows = new List<Il2CppYgomGame.Menu.CharaFilterRow>();
                for (int i = 0; i < content.childCount; i++)
                {
                    var row = content.GetChild(i)?.GetComponent<
                        Il2CppYgomGame.Menu.CharaFilterRow>();
                    if (row != null && row.gameObject.activeInHierarchy)
                        rows.Add(row);
                }
                if (rows.Count == 0) return;

                int flat = 0;
                var fillerCells = new List<GameObject>();
                foreach (var row in rows)
                {
                    var buttons = row.buttons;
                    var levels = row.levels;
                    if (buttons == null) continue;

                    for (int c = 0; c < buttons.Length; c++)
                    {
                        var go = buttons[c]?.gameObject;
                        if (go == null || !go.activeInHierarchy) continue;

                        int itemIdx = _items.FindIndex(it => it.Go == go);

                        if (flat >= cids.Count)
                        {
                            // Grid filler after the last real character.
                            if (itemIdx >= 0) fillerCells.Add(go);
                            continue;
                        }

                        int cid = cids[flat];
                        flat++;
                        if (itemIdx < 0) continue;

                        string name = ResolveCharaName(cid);
                        if (string.IsNullOrEmpty(name)) continue;

                        string lv = null;
                        try
                        {
                            if (levels != null && c < levels.Length)
                                lv = levels[c]?.text;
                        }
                        catch { }

                        _items[itemIdx].Label = string.IsNullOrWhiteSpace(lv)
                            ? name : $"{name}, {lv.Trim()}";
                        DebugLogger.Log(LogCategory.Handler, "Dialog",
                            $"CharaFilter cell {flat - 1}: cid={cid} -> " +
                            $"\"{_items[itemIdx].Label}\"");
                    }
                }

                if (fillerCells.Count > 0)
                    _items.RemoveAll(it => fillerCells.Contains(it.Go));

                if (flat < cids.Count)
                {
                    // More characters than instantiated cells — the scroll
                    // view recycles rows. Off-screen entries are unreachable
                    // for now; log so the limitation is visible in reports.
                    DebugLogger.Log(LogCategory.Handler, "Dialog",
                        $"CharaFilter: {cids.Count - flat} of {cids.Count} " +
                        $"charas beyond the instantiated rows");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] ApplyCharaFilterLabels error: {ex.Message}");
            }
        }

        // james54481, 2026-11-06: tutorial choices are native DummyButtons,
        // not the later CharaFilter character list. Never infer identities by index.
        // james54481, 2026-11-07: EX-trader selectors use real Buttons named
        // "vl", which the generic layout filter intentionally skips elsewhere.
        // james54481, 2026-11-07: OpenPack uses a 3D pointer surface rather
        // than a visible Unity button. Keep this separate from trade callbacks.
        private float _openPackNextInput;
        private void AddOpenPackControl(GameObject root)
        {
            if (root == null || root.name != "OpenPack") return;
            var component = root.GetComponent<Il2CppYgomSystem.UI.ViewController>();
            if (component == null) return;
            var vc = new Il2CppYgomGame.OpenPack.OpenPackViewController(component.Pointer);
            // Hidden template buttons and unrevealed card text are not controls.
            _items.Clear();
            _items.Add(new DialogItem
            {
                Go = root, Label = Loc.Get("open_pack_continue"), Type = ItemType.Button,
                NativeAction = () =>
                {
                    if (root != _dialogRoot || !root.activeInHierarchy
                        || GetTopVcInstanceId("dialog") != root.GetInstanceID()
                        || Time.unscaledTime < _openPackNextInput) return;
                    var events = UnityEngine.EventSystems.EventSystem.current;
                    if (events == null) return;
                    _openPackNextInput = Time.unscaledTime + 0.75f;
                    var data = new UnityEngine.EventSystems.PointerEventData(events)
                    {
                        button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
                        position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                    };
                    vc.OnPointerClick(data);
                    MelonLogger.Msg("[OpenPack] Requested native pointer advance; no trade callback invoked");
                    _postActivationRescanDelay = 0.75f;
                }
            });
        }

        private void AddExTraderEntries(GameObject root)
        {
            if (root == null || root.name != "HtjsonDialog"
                || !AccessibleUiText.ReadParts(root).Contains("交易商 EX")) return;
            int added = 0;
            foreach (var button in root.GetComponentsInChildren<Button>(false))
            {
                if (button == null || !button.IsInteractable() || button.gameObject.name != "vl"
                    || button.transform.parent?.name != "ScrollContent") continue;
                string label = AccessibleUiText.Read(button.gameObject);
                if (string.IsNullOrWhiteSpace(label)) continue;
                _items.RemoveAll(item => item.Go == button.gameObject);
                _items.Insert(added++, new DialogItem
                {
                    Go = root, Label = label, Type = ItemType.Button,
                    NativeAction = () =>
                    {
                        if (root != _dialogRoot || !LabelExtractor.IsAlive(button.gameObject)
                            || !button.gameObject.activeInHierarchy || !button.IsInteractable()) return;
                        var rect = button.transform.TryCast<RectTransform>();
                        var events = UnityEngine.EventSystems.EventSystem.current;
                        if (rect == null || events == null) return;
                        var canvas = button.GetComponentInParent<Canvas>();
                        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                            ? canvas.worldCamera : null;
                        var data = new UnityEngine.EventSystems.PointerEventData(events)
                        {
                            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)),
                            button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
                        };
                        var hits = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                        events.RaycastAll(data, hits);
                        if (hits.Count == 0 || hits[0].gameObject == null
                            || !hits[0].gameObject.transform.IsChildOf(rect))
                        {
                            ScreenReader.Say(Loc.Get("dialog_click_error"));
                            return;
                        }
                        data.pointerCurrentRaycast = hits[0];
                        MelonLogger.Msg($"[ExTraderEntry] Native click: {label}");
                        UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data,
                            UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                        UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data,
                            UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                        UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data,
                            UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                    }
                });
            }
            if (added > 0) MelonLogger.Msg($"[ExTraderEntry] Added {added} native activity entries");
        }

        private void ApplyTutorialCharacterChoices(GameObject root)
        {
            if (root == null || root.name != "TutorialChara") return;
            var component = root.GetComponent<Il2CppYgomSystem.UI.ViewController>();
            if (component == null) return;
            var vc = new Il2CppYgomGame.Menu.TutorialCharaSelectViewController(component.Pointer);
            int ordinal = 0;
            foreach (var item in _items)
            {
                if (item.Go == null || item.Go.name != "DummyButton") continue;
                var button = item.Go.GetComponent<Button>();
                if (button == null) continue;
                int number = ++ordinal;
                int? knownCid = ReadTutorialCharacterBinding(button, vc);
                string knownName = knownCid.HasValue ? ResolveCharaName(knownCid.Value) : null;
                item.Go = root; // NativeAction validates the current dialog instance.
                item.LiveLabel = () => knownName == null ? Loc.Get("tutorial_character_option", number)
                    : vc.cid == knownCid ? Loc.Get("deck_auto_selected", knownName) : knownName;
                item.Label = item.LiveLabel();
                item.NativeAction = () =>
                {
                    if (!LabelExtractor.IsAlive(button.gameObject) || !button.IsInteractable()) return;
                    button.onClick.Invoke(); // Preserve the game's own bound identity.
                    knownCid = vc.cid;
                    knownName = ResolveCharaName(vc.cid);
                    MelonLogger.Msg($"[TutorialCharacter] option={number} selectedCid={vc.cid} name={knownName ?? "UNKNOWN"}");
                    ScreenReader.Say(knownName == null ? Loc.Get("tutorial_character_unknown")
                        : Loc.Get("deck_auto_selected", knownName));
                };
            }
            // Submit remains a separate native button and a deliberate user action.
            foreach (var image in root.GetComponentsInChildren<Image>(false))
                DebugLogger.Log(LogCategory.Handler, "TutorialCharacter", $"Image: {image.gameObject.name} sprite={image.sprite?.name}");
        }

        private void BuildCharacterChoices(
            Il2CppYgomGame.Menu.CharaFilterDialogViewController vc, GameObject root)
        {
            var native = vc.GetCurrentCharaList();
            if (native == null || native.Count == 0) return;
            var choices = new List<DialogItem>();
            var seen = new HashSet<int>();
            int selected = CharacterChoicePolicy.ReadSingle(ReadCharacterSelection(vc));
            DialogItem confirm = null;
            for (int i = 0; i < native.Count; i++)
            {
                int cid = native[i];
                if (cid <= 0 || !seen.Add(cid)) continue;
                string name = ResolveCharaName(cid);
                if (string.IsNullOrWhiteSpace(name)) continue;
                choices.Add(new DialogItem
                {
                    Go = root, Label = name, Type = ItemType.Button,
                    LiveLabel = () => CharacterChoicePolicy.ReadSingle(ReadCharacterSelection(vc)) == cid
                        ? Loc.Get("deck_auto_selected", name) : name,
                    NativeAction = () =>
                    {
                        // Revalidate against live game data before sending an identity.
                        var current = vc.GetCurrentCharaList();
                        if (!vc.CharaBtnEnable || current == null || !current.Contains(cid)
                            || (Il2CppYgomGame.Menu.CharaFilterDialogViewController.grayedList != null && Il2CppYgomGame.Menu.CharaFilterDialogViewController.grayedList.Contains(cid)))
                        {
                            ScreenReader.Say(Loc.Get("dialog_click_error"));
                            return;
                        }
                        _characterSelectionBusy = true;
                        MelonCoroutines.Start(CharacterPortraitBindings.Select(vc, cid,
                            () => LabelExtractor.IsAlive(root)
                                && GetTopVcInstanceId(_activeManager) == root.GetInstanceID(),
                            clicked =>
                        {
                        _characterSelectionBusy = false;
                        if (!clicked)
                        {
                            selected = -1;
                            ScreenReader.Say(Loc.Get("character_selection_mismatch"));
                            return;
                        }
                        var actual = ReadCharacterSelection(vc);
                        MelonLogger.Msg($"[CharacterSelect] R10 requested={cid} actual=[{string.Join(",", actual)}] gate={vc.isGate} button={ReadCharacterActionLabel(vc)}");
                        if (CharacterChoicePolicy.ReadSingle(actual) != cid)
                        {
                            selected = -1;
                            ScreenReader.Say(Loc.Get("character_selection_mismatch"));
                            return;
                        }
                        selected = cid;
                        ScreenReader.Say(Loc.Get("character_selection_ready", name));
                        // Keep focus on the spoken character, with Confirm immediately below.
                        if (GetTopVcInstanceId(_activeManager) == root.GetInstanceID()
                            && confirm != null)
                        {
                            var focused = _items[_focusIndex];
                            _items.Remove(confirm);
                            _focusIndex = _items.IndexOf(focused);
                            _items.Insert(_focusIndex + 1, confirm);
                        }
                        }));
                    }
                });
            }
            if (choices.Count == 0) return;
            confirm = new DialogItem
            {
                Go = root, Label = ReadCharacterActionLabel(vc), Type = ItemType.Button,
                LiveLabel = () => ReadCharacterActionLabel(vc),
                NativeAction = () =>
                {
                    var current = vc.GetCurrentCharaList();
                    var actual = ReadCharacterSelection(vc);
                    bool available = current != null && current.Contains(selected)
                        && !(Il2CppYgomGame.Menu.CharaFilterDialogViewController.grayedList != null
                            && Il2CppYgomGame.Menu.CharaFilterDialogViewController.grayedList.Contains(selected));
                    if (!CharacterChoicePolicy.CanConfirm(selected, actual, available, vc.CharaBtnEnable))
                    {
                        MelonLogger.Msg($"[CharacterSelect] R9 blocked requested={selected} actual=[{string.Join(",", actual)}] enabled={vc.CharaBtnEnable}");
                        ScreenReader.Say(Loc.Get("character_selection_mismatch"));
                        return;
                    }
                    MelonLogger.Msg($"[CharacterSelect] confirm cid={selected}, gate={vc.isGate}");
                    vc.OnClick();
                }
            };
            choices.Add(confirm);
            if (vc.pulldownText != null)
                choices.Add(new DialogItem
                {
                    Go = root, Type = ItemType.Button,
                    Label = vc.pulldownText.text,
                    LiveLabel = () => vc.pulldownText.text,
                    NativeAction = () => vc.OnClickPullDown()
                });
            _items.Clear();
            _items.AddRange(choices);
            MelonLogger.Msg($"[CharacterSelect] R9 characters={seen.Count} selected=[{string.Join(",", ReadCharacterSelection(vc))}] gate={vc.isGate} button={ReadCharacterActionLabel(vc)}");
        }

        private static List<int> ReadCharacterSelection(
            Il2CppYgomGame.Menu.CharaFilterDialogViewController vc)
        {
            var result = new List<int>();
            var filters = vc.GetFilters();
            if (filters != null)
                for (int i = 0; i < filters.Count; i++) result.Add(filters[i]);
            return result;
        }

        private static string ReadCharacterActionLabel(
            Il2CppYgomGame.Menu.CharaFilterDialogViewController vc)
        {
            string text = vc.okButtonLabel?.text;
            return string.IsNullOrWhiteSpace(text) ? vc.GetOKButtonLabel() : text.Trim();
        }

        /// <summary>Resolves a character id to a display name via CharaUtil.</summary>
        private static string ResolveCharaName(int cid)
        {
            if (cid <= 0) return null;
            foreach (var resolver in new Func<int, string>[]
            {
                Il2CppYgomGame.Utility.CharaUtil.GetNameWithSeries,
                Il2CppYgomGame.Utility.CharaUtil.GetNameAndSeries,
                Il2CppYgomGame.Utility.CharaUtil.GetName
            })
            {
                try
                {
                    string v = resolver(cid);
                    if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
                }
                catch { }
            }
            return null;
        }

        /// <summary>
        /// Deck accessory dialogs: the sleeve/mat picker cells and preview
        /// buttons are image-only, so the generic scan yields bare GO names.
        /// Detects the three accessory VCs and relabels their items from the
        /// VC's own data (SleeveUtil / MatUtil name resolvers).
        /// </summary>
        private void ApplyAccessoryLabels(GameObject dialogRoot)
        {
            try
            {
                var hub = dialogRoot.GetComponent<
                    Il2CppYgomGame.Deck.AccessoryDialogViewController>();
                if (hub != null)
                {
                    ApplyAccessoryHubLabels(hub);
                    return;
                }

                var list = dialogRoot.GetComponent<
                    Il2CppYgomGame.Customize.AccessoriesListDialogViewController>();
                if (list != null)
                {
                    ApplyAccessoriesListLabels(list);
                    return;
                }

                var confirm = dialogRoot.GetComponent<
                    Il2CppYgomGame.Customize.AccessoryChangeConfirmDialogViewController>();
                if (confirm != null)
                    ApplyAccessoryConfirmLabels(confirm);
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] ApplyAccessoryLabels error: {ex.Message}");
            }
        }

        /// <summary>
        /// AccessoryDialogViewController (deck editor accessory hub): labels
        /// the sleeve/mat/ace-card preview buttons with the currently equipped
        /// item's name so the user hears what is set before changing it.
        /// </summary>
        private void ApplyAccessoryHubLabels(
            Il2CppYgomGame.Deck.AccessoryDialogViewController vc)
        {
            // GetName output is self-describing ("Card Sleeves: Default" /
            // "Game Mat: Default" — 2026-07-11 log), so only wrap it in our
            // category prefix when resolution fell back to the raw id.
            string sleeveName = BuildAccessoryLabel("accessory_sleeve",
                Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Sleeve,
                vc.sleeveId);
            string matName = BuildAccessoryLabel("accessory_mat",
                Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Mat,
                vc.matId);
            string aceName = null;
            try { aceName = vc.aceCardName?.text; } catch { }

            DebugLogger.Log(LogCategory.Handler, "Dialog",
                $"Accessory hub: deckId={vc.deckId} sleeveId={vc.sleeveId} " +
                $"matId={vc.matId} locked={vc.isLocked}");

            Transform sleeveTf = null, matTf = null, aceTf = null;
            try { sleeveTf = vc.sleeveImage?.transform; } catch { }
            try { matTf = vc.matImage?.transform; } catch { }
            try { aceTf = vc.aceCardImage?.transform; } catch { }

            foreach (var item in _items)
            {
                if (item.Go == null) continue;
                var tf = item.Go.transform;

                // The sleeve/mat/ace-card areas are zoom PREVIEWS (they open
                // an image-only TextureImageDialog — 2026-07-11 user log).
                // The actual change flow is the game's own "Change
                // accessories" / "Change card" buttons on this dialog. Mark
                // the previews so users don't mistake them for the picker.
                if (IsSameOrRelated(tf, sleeveTf))
                    item.Label = Loc.Get("accessory_preview", sleeveName);
                else if (IsSameOrRelated(tf, matTf))
                    item.Label = Loc.Get("accessory_preview", matName);
                else if (IsSameOrRelated(tf, aceTf))
                    item.Label = Loc.Get("accessory_preview",
                        Loc.Get("accessory_ace",
                            string.IsNullOrWhiteSpace(aceName)
                                ? Loc.Get("accessory_none") : aceName.Trim()));
            }
        }

        /// <summary>
        /// AccessoriesListDialogViewController (sleeve/mat/emblem picker):
        /// maps the visible grid cells to the dialog's display-order id list
        /// (setupList) and relabels them with the accessory name, plus
        /// "current" / "new" markers. Cells beyond the data are grid fillers
        /// and get removed. Off-screen entries (ScrollRect row recycling) are
        /// unreachable — logged as a known limitation.
        /// </summary>
        private RectTransform _pendingPlayerIconTab;
        private GameObject _playerIconRefreshRoot;
        private string _pendingPlayerIconAsset;

        private void ApplyPlayerIconLabels(
            Il2CppYgomGame.Customize.AccessoriesListDialogViewController vc)
        {
            var content = vc.scrollRect?.content;
            if (content == null) return;
            var root = vc.gameObject;
            _items.RemoveAll(item => item.Go != null
                && (item.Go.name == "Scrollbar" || item.Go.transform.IsChildOf(content)));

            var tabs = new List<DialogItem>();
            var tabParent = vc.tabParent;
            if (tabParent != null)
            {
                foreach (var rect in tabParent.GetComponentsInChildren<RectTransform>(false))
                {
                    if (!rect.name.StartsWith("Tab", StringComparison.Ordinal)
                        || !int.TryParse(rect.name.Substring(3), out _)) continue;
                    string label = AccessibleUiText.Read(rect.gameObject);
                    if (string.IsNullOrWhiteSpace(label)) continue;
                    if (rect.Find("Select")?.gameObject.activeInHierarchy == true)
                    {
                        label = Loc.Get("friend_tab_selected", label);
                        if (rect == _pendingPlayerIconTab) _focusIndex = tabs.Count;
                    }
                    tabs.Add(new DialogItem
                    {
                        Go = root, Label = label, Type = ItemType.Button,
                        NativeAction = () =>
                        {
                            if (!ClickDialogTab(rect)) return;
                            _pendingPlayerIconTab = rect;
                            _playerIconRefreshRoot = root;
                            _scanned = false;
                            _scanDelay = 0.35f;
                        }
                    });
                }
            }

            _pendingPlayerIconTab = null;
            int position = 0;
            foreach (var row in content.GetComponentsInChildren<Il2CppYgomGame.Customize.AccessoriesListRow>(false))
            {
                var buttons = row.buttons;
                if (buttons == null) continue;
                for (int column = 0; column < buttons.Count; column++)
                {
                    var button = buttons[column];
                    if (button == null || !button.gameObject.activeInHierarchy || !button.interactable) continue;
                    var graphic = row.images != null && column < row.images.Count ? row.images[column] : null;
                    string asset = graphic?.TryCast<Image>()?.sprite?.name
                        ?? graphic?.TryCast<RawImage>()?.texture?.name;
                    if (string.IsNullOrWhiteSpace(asset)) continue;
                    position++;
                    string label = asset switch
                    {
                        "IconE7001" => Loc.Get("profile_icon_yugi"),
                        "IconE27000000" => Loc.Get("profile_icon_green_crown"),
                        _ => Loc.Get("profile_icon_slot", position)
                    };
                    if (asset.StartsWith("IconE", StringComparison.Ordinal)
                        && asset.Substring(5) == vc.curAccessoryId)
                        label = Loc.Get("accessory_current", label);
                    if (asset == _pendingPlayerIconAsset) _focusIndex = tabs.Count;
                    tabs.Add(new DialogItem
                    {
                        Go = root,
                        Label = label,
                        Type = ItemType.Button,
                        NativeAction = () =>
                        {
                            if (button == null || !button.gameObject.activeInHierarchy || !button.interactable
                                || graphic == null || !asset.StartsWith("IconE", StringComparison.Ordinal))
                                return;
                            string liveAsset = graphic.TryCast<Image>()?.sprite?.name
                                ?? graphic.TryCast<RawImage>()?.texture?.name;
                            string id = asset.Substring(5);
                            if (liveAsset != asset || !int.TryParse(id, out _)) return;
                            _pendingPlayerIconAsset = asset;
                            _playerIconRefreshRoot = root;
                            vc.OnClickAccessory(id, row);
                            _scanned = false;
                            _scanDelay = 0.35f;
                        }
                    });
                    DebugLogger.Log(LogCategory.Handler, "Dialog", $"Player icon slot {position}: asset={asset}");
                }
            }
            _pendingPlayerIconAsset = null;
            _items.InsertRange(0, tabs);
        }

        private void ApplyGuideBingoTabs(GameObject root)
        {
            var tabs = ReadEventDetailTabs(root);
            if (tabs.Count != 2 || tabs[0].Label == tabs[1].Label) return;
            _eventDetailTabRoot = root;
            _eventDetailSelectedTab = tabs.Find(tab => tab.Selected).Label;
            AddEventDetailParagraphs(root);
            _items.RemoveAll(item => item.Go != null && item.Go.name == "Scrollbar");
            if (GetTopVcRoot("content")?.name == "DDGuide"
                && tabs.Any(tab => tab.Selected && tab.Label == "推薦獎勵"))
                ApplyGuideBingoRewardLabels(root);

            _items.RemoveAll(item => item.Go != null && tabs.Any(tab => item.Go.transform.IsChildOf(tab.Rect)));
            int index = 0;
            foreach (var tab in tabs)
            {
                if (tab.Selected && tab.Rect == _pendingPlayerIconTab) _focusIndex = index;
                _items.Insert(index++, new DialogItem
                {
                    Go = root,
                    Label = tab.Selected ? Loc.Get("friend_tab_selected", tab.Label) : tab.Label,
                    Type = ItemType.Button,
                    NativeAction = () =>
                    {
                        if (tab.Selected)
                        {
                            ScreenReader.Say(Loc.Get("friend_tab_selected", tab.Label));
                            return;
                        }
                        if (!ClickDialogTab(tab.Rect)) return;
                        _pendingPlayerIconTab = tab.Rect;
                        _playerIconRefreshRoot = root;
                        _scanned = false;
                        _scanDelay = 0.35f;
                    }
                });
            }
            _pendingPlayerIconTab = null;
        }

        private void ApplyGuideBingoRewardLabels(GameObject root)
        {
            var texts = AccessibleUiText.ReadParts(root);
            string cardHeading = texts.FirstOrDefault(part => System.Text.RegularExpressions.Regex.IsMatch(
                part, @"^\[\s*[0-9]+\s*號賓果卡\s*\]"));
            if (cardHeading != null)
            {
                var cardParts = texts.Skip(texts.IndexOf(cardHeading))
                    .TakeWhile(part => !part.Contains("填滿賓果卡", StringComparison.Ordinal)
                        && !System.Text.RegularExpressions.Regex.IsMatch(part, @"^[0-9]+號賓果卡已完成$"))
                    .Where(part => part != "關閉").Distinct().ToArray();
                int section = _items.FindIndex(item => item.Label == "推薦的活動獎勵");
                if (section >= 0 && cardParts.Length > 0)
                    _items.Insert(section + 1, new DialogItem { Go = root, Type = ItemType.Header,
                        Label = string.Join("。", cardParts) });
            }

            foreach (var item in _items)
            {
                if (item.Go == null || item.Type != ItemType.Header) continue;
                var match = System.Text.RegularExpressions.Regex.Match(item.Label ?? "", @"^([0-9]+)號賓果卡已完成$");
                if (!match.Success) continue;
                for (var row = item.Go.transform.parent; row != null && row != root.transform; row = row.parent)
                {
                    var parts = AccessibleUiText.ReadParts(row.gameObject).Distinct().ToArray();
                    if (parts.Length > 2) break;
                    if (parts.Length != 2 || !int.TryParse(parts[1], out int count) || count <= 0) continue;
                    bool gem = row.GetComponentsInChildren<Image>(false)
                        .Any(image => image.sprite?.name == "ItemA0001");
                    if (gem)
                    {
                        string name = Il2CppYgomGame.Utility.ItemUtil.GetName(1);
                        item.Label = Loc.Get("guide_bingo_sheet_reward", match.Groups[1].Value, name, count);
                    }
                    break;
                }
                if (item.Label == match.Value)
                    item.Label = Loc.Get("guide_bingo_sheet_condition", match.Groups[1].Value);
            }
        }

        internal static bool ClickDialogTab(RectTransform tab)
        {
            if (tab == null || !tab.gameObject.activeInHierarchy) return false;
            var system = UnityEngine.EventSystems.EventSystem.current;
            if (system == null) return false;
            var canvas = tab.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            var data = new UnityEngine.EventSystems.PointerEventData(system)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, tab.TransformPoint(tab.rect.center)),
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
            };
            var hits = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            system.RaycastAll(data, hits);
            if (hits.Count == 0) return false;
            var hit = hits[0];
            if (hit.gameObject == null || !hit.gameObject.transform.IsChildOf(tab)) return false;
            data.pointerCurrentRaycast = hit;
            return UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hit.gameObject, data,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler) != null;
        }

        private void ApplyAccessoriesListLabels(
            Il2CppYgomGame.Customize.AccessoriesListDialogViewController vc)
        {
            if (vc.Mode == Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Emblem)
            {
                ApplyPlayerIconLabels(vc);
                return;
            }

            var ids = vc.setupList;
            if (ids == null || ids.Count == 0)
            {
                DebugLogger.Log(LogCategory.Handler, "Dialog",
                    "Accessories list: setupList empty");
                return;
            }

            string currentId = null;
            try { currentId = vc.curAccessoryId; } catch { }
            var mode = vc.Mode;

            var content = vc.scrollRect?.content;
            if (content == null) return;

            int flat = 0;
            var fillerCells = new List<GameObject>();
            for (int i = 0; i < content.childCount; i++)
            {
                var row = content.GetChild(i)?.GetComponent<
                    Il2CppYgomGame.Customize.AccessoriesListRow>();
                if (row == null || !row.gameObject.activeInHierarchy) continue;

                var buttons = row.buttons;
                if (buttons == null) continue;
                var newIcons = row.newIcons;

                for (int c = 0; c < buttons.Count; c++)
                {
                    var go = buttons[c]?.gameObject;
                    if (go == null || !go.activeInHierarchy) continue;

                    int itemIdx = _items.FindIndex(it => it.Go == go);

                    if (flat >= ids.Count)
                    {
                        // Grid filler after the last real accessory
                        if (itemIdx >= 0) fillerCells.Add(go);
                        continue;
                    }

                    string id = ids[flat];
                    flat++;

                    // The game pads setupList to the row width with empty
                    // ids (2026-07-11 log: 2 sleeves -> ids [4000, 4080,
                    // "", "", ""]). Those cells are placeholders — drop them.
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        if (itemIdx >= 0) fillerCells.Add(go);
                        continue;
                    }

                    if (itemIdx < 0) continue;

                    string label = ResolveAccessoryName(mode, id);
                    if (!string.IsNullOrEmpty(currentId) && id == currentId)
                        label = Loc.Get("accessory_current", label);
                    try
                    {
                        if (newIcons != null && c < newIcons.Count
                            && newIcons[c] != null
                            && newIcons[c].gameObject.activeSelf)
                            label = Loc.Get("accessory_new", label);
                    }
                    catch { }

                    _items[itemIdx].Label = label;
                    DebugLogger.Log(LogCategory.Handler, "Dialog",
                        $"Accessory cell {flat - 1}: id={id} -> \"{label}\"");
                }
            }

            if (fillerCells.Count > 0)
                _items.RemoveAll(it => fillerCells.Contains(it.Go));

            DebugLogger.Log(LogCategory.Handler, "Dialog",
                $"Accessories list: mode={mode} ids={ids.Count} " +
                $"cells mapped={flat} current={currentId ?? "?"}");

            if (flat < ids.Count)
            {
                // More accessories than instantiated cells — the scroll view
                // recycles rows. Off-screen entries are unreachable for now.
                DebugLogger.Log(LogCategory.Handler, "Dialog",
                    $"Accessories list: {ids.Count - flat} of {ids.Count} " +
                    $"entries beyond the instantiated rows");
            }
        }

        /// <summary>
        /// AccessoryChangeConfirmDialogViewController: names the sleeve/mat
        /// apply-toggles (image checkboxes) with their state, and replaces
        /// junk labels on the known yes / no-change buttons. Scope buttons
        /// (this deck / character decks / series decks) carry real text
        /// labels the generic extractor already reads.
        /// </summary>
        private void ApplyAccessoryConfirmLabels(
            Il2CppYgomGame.Customize.AccessoryChangeConfirmDialogViewController vc)
        {
            Transform protectorTf = null, duelFieldTf = null,
                yesTf = null, noChangeTf = null;
            try { protectorTf = vc.protectorToggle?.transform; } catch { }
            try { duelFieldTf = vc.duelFieldToggle?.transform; } catch { }
            try { yesTf = vc.yesButton?.transform; } catch { }
            try { noChangeTf = vc.nochangeButton?.transform; } catch { }

            bool protectorOn = false, duelFieldOn = false;
            try { protectorOn = vc.protectorToggle?.isOn ?? false; } catch { }
            try { duelFieldOn = vc.duelFieldToggle?.isOn ?? false; } catch { }

            foreach (var item in _items)
            {
                if (item.Go == null) continue;
                var tf = item.Go.transform;

                if (IsSameOrRelated(tf, protectorTf))
                    item.LiveLabel = () => Loc.Get("accessory_confirm_sleeve_toggle",
                        Loc.Get(vc.protectorToggle?.isOn == true ? "accessory_checked" : "accessory_unchecked"));
                else if (IsSameOrRelated(tf, duelFieldTf))
                    item.LiveLabel = () => Loc.Get("accessory_confirm_mat_toggle",
                        Loc.Get(vc.duelFieldToggle?.isOn == true ? "accessory_checked" : "accessory_unchecked"));
                else if (IsSameOrRelated(tf, yesTf) && IsJunkLabel(item.Label, item.Go))
                    item.Label = Loc.Get("accessory_confirm_yes");
                else if (IsSameOrRelated(tf, noChangeTf) && IsJunkLabel(item.Label, item.Go))
                    item.Label = Loc.Get("accessory_confirm_nochange");
            }

            DebugLogger.Log(LogCategory.Handler, "Dialog",
                $"Accessory confirm: sleeveToggle={protectorOn} " +
                $"matToggle={duelFieldOn}");
        }

        /// <summary>
        /// Auto Deck Build dialog (AutoDeckDialogViewController, pushed from
        /// DeckEdit2ViewController.AutoClicked()): the All/Rest, "no card",
        /// and skill options are YgomToggle checkboxes. The generic scan
        /// yields only their static row text, with no indication of which is
        /// currently selected and no explanation when a choice is greyed
        /// out (isXSelectable=false). Also labels the advanced-options
        /// accordion toggle and the main-deck-size control from the VC's
        /// own live data. The confirm/cancel buttons at the bottom are the
        /// base CommonDialogViewController Button1-4 and are already reached
        /// by the plain generic Button scan — no special-casing needed there.
        /// </summary>
        private void ApplyAutoDeckLabels(GameObject dialogRoot)
        {
            try
            {
                var vc = dialogRoot.GetComponent<
                    Il2CppYgomGame.Deck.AutoDeckDialogViewController>();
                if (vc == null) return;

                LabelAutoDeckToggle(vc.allButton, vc.allText,
                    vc.isAllOrRestSelectable, vc.allInvalidAlert);
                LabelAutoDeckToggle(vc.restButton, vc.restText,
                    vc.isAllOrRestSelectable, vc.restInvalidAlert);
                LabelAutoDeckToggle(vc.noCardButton, vc.noCardText,
                    vc.isNoCardSelectable, null);
                LabelAutoDeckToggle(vc.skillButton, vc.skillText,
                    vc.isSkillSelectable, null);

                // Advanced-options accordion header
                try
                {
                    var accTitleTf = vc.accordionTitle?.transform;
                    var item = accTitleTf == null ? null : _items.Find(it =>
                        it.Go != null && IsSameOrRelated(it.Go.transform, accTitleTf));
                    if (item != null)
                    {
                        string title = LabelExtractor.StripRichText(
                            vc.accordionTitle?.text ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(title))
                            title = Loc.Get("deck_auto_advanced");
                        item.Label = Loc.Get(
                            vc.accOpened ? "deck_auto_expanded" : "deck_auto_collapsed",
                            title);
                        string accordionTitle = title;
                        var target = vc.accElement?.GetTargetButton()?.gameObject ?? item.Go;
                        item.Go = dialogRoot;
                        item.SettingsTarget = target;
                        item.LiveLabel = () => Loc.Get(vc.accOpened ? "deck_auto_expanded" : "deck_auto_collapsed", accordionTitle);
                        item.NativeAction = () => {
                            if (GetTopVcRoot("dialog") != dialogRoot || !LabelExtractor.IsAlive(target)
                                || !target.activeInHierarchy) return;
                            // The native button updates both the condition flag
                            // and the accordion layout. AccClicked alone only
                            // runs part of that click chain.
                            var events = UnityEngine.EventSystems.EventSystem.current;
                            if (events == null) return;
                            var data = new UnityEngine.EventSystems.PointerEventData(events);
                            UnityEngine.EventSystems.ExecuteEvents.Execute(target, data,
                                UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                            UnityEngine.EventSystems.ExecuteEvents.Execute(target, data,
                                UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                            UnityEngine.EventSystems.ExecuteEvents.Execute(target, data,
                                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                            _autoDeckFocusTarget = target;
                            _tabRescanDelay = 0.7f;
                        };
                    }
                }
                catch { }

                // Main-deck-size control
                try
                {
                    var deckNumTf = vc.deckNumText?.transform;
                    var item = deckNumTf == null ? null : _items.Find(it =>
                        it.Go != null && it.Go != dialogRoot && IsSameOrRelated(it.Go.transform, deckNumTf));
                    if (item != null)
                    {
                        string current = vc.deckNumText?.text;
                        item.Label = Loc.Get("deck_auto_size",
                            string.IsNullOrWhiteSpace(current) ? "?" : current.Trim(),
                            vc.deckNumMin, vc.deckNumMax);
                        item.LiveLabel = () => Loc.Get("deck_auto_size", vc.curDeckNum, vc.deckNumMin, vc.deckNumMax);
                        var target = item.Go;
                        item.Go = dialogRoot;
                        item.SettingsTarget = target;
                        item.NativeAction = () => {
                            if (GetTopVcRoot("dialog") == dialogRoot) vc.DeckNumClicked();
                        };
                    }
                }
                catch { }

                DebugLogger.Log(LogCategory.Handler, "Dialog",
                    $"AutoDeck dialog: allOrRest={vc.allOrRest} noCard={vc.noCard} " +
                    $"skill={vc.skillChecked} deckNum={vc.curDeckNum} " +
                    $"accOpened={vc.accOpened}");
                _items.Insert(0, new DialogItem { Go = dialogRoot, Type = ItemType.Information, Label = Loc.Get("deck_auto_navigation_help") });
                if (!vc.accOpened) _items.RemoveAll(item => {
                    var target = item.SettingsTarget ?? item.Go;
                    if (target == null || target == dialogRoot) return false;
                    return (vc.noCardButton != null && target.transform.IsChildOf(vc.noCardButton.transform))
                        || (vc.skillButton != null && target.transform.IsChildOf(vc.skillButton.transform))
                        || (vc.deckNumText != null && IsSameOrRelated(target.transform, vc.deckNumText.transform));
                });
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] ApplyAutoDeckLabels error: {ex.Message}");
            }
        }

        /// <summary>
        /// Labels a single Auto Deck Build toggle row with its live text plus
        /// selected/not-selected state, and the game's own invalid-alert text
        /// when the option is currently greyed out (isXSelectable=false).
        /// </summary>
        private void LabelAutoDeckToggle(Il2CppYgomSystem.UI.YgomToggle toggle,
            Text text, bool selectable, Text invalidAlert)
        {
            if (toggle == null) return;
            try
            {
                var tf = toggle.transform;
                var item = _items.Find(it =>
                    it.Go != null && IsSameOrRelated(it.Go.transform, tf));
                if (item == null) return;

                string baseText = LabelExtractor.StripRichText(text?.text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(baseText)) baseText = item.Label;

                bool isOn = toggle.isOn;
                string label = Loc.Get(
                    isOn ? "deck_auto_selected" : "deck_auto_not_selected", baseText);

                if (!selectable)
                {
                    string reason = LabelExtractor.StripRichText(
                        invalidAlert?.text ?? "").Trim();
                    if (!string.IsNullOrEmpty(reason))
                        label = Loc.Get("deck_auto_unavailable", label, reason);
                }

                item.Label = label;
                string toggleText = baseText;
                item.LiveLabel = () => {
                    string live = Loc.Get(toggle.isOn ? "deck_auto_selected" : "deck_auto_not_selected", toggleText);
                    string reason = LabelExtractor.StripRichText(invalidAlert?.text ?? "").Trim();
                    return !selectable && !string.IsNullOrWhiteSpace(reason) ? Loc.Get("deck_auto_unavailable", live, reason) : live;
                };
                item.DeferredActivationLabel = true;
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] LabelAutoDeckToggle error: {ex.Message}");
            }
        }

        /// <summary>
        /// Resolves an accessory id to a label, wrapping it in the given
        /// category prefix (e.g. "Card sleeve: {0}") only when name
        /// resolution fell back to the raw id — resolved names already
        /// carry their category ("Card Sleeves: Default").
        /// </summary>
        private static string BuildAccessoryLabel(string prefixKey,
            Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE mode,
            int id)
        {
            string raw = id.ToString();
            string name = ResolveAccessoryName(mode, raw);
            return name == raw ? Loc.Get(prefixKey, name) : name;
        }

        /// <summary>
        /// Resolves an accessory id to a display name for the given picker
        /// mode (SleeveUtil for sleeves, MatUtil for mats). Falls back to the
        /// raw id when the id isn't numeric or the resolver has no name
        /// (e.g. emblems, which have no Util resolver).
        /// </summary>
        private static string ResolveAccessoryName(
            Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE mode,
            string id)
        {
            try
            {
                if (int.TryParse(id, out int numId))
                {
                    string name = null;
                    switch (mode)
                    {
                        case Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Sleeve:
                        case Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Shop_Sleeve:
                            name = Il2CppYgomGame.Utility.SleeveUtil.GetName(numId);
                            break;
                        case Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Mat:
                        case Il2CppYgomGame.Customize.AccessoriesListDialogViewController.MODE.Shop_Mat:
                            name = Il2CppYgomGame.Utility.MatUtil.GetName(numId);
                            break;
                    }
                    if (!string.IsNullOrWhiteSpace(name))
                        return LabelExtractor.StripRichText(name).Trim();
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] ResolveAccessoryName({mode}, {id}) error: {ex.Message}");
            }
            return id;
        }

        /// <summary>
        /// True when the extracted label is unusable for speech: empty, the
        /// bare GO name, a generic "Button", or hardcoded Japanese.
        /// </summary>
        private static bool IsJunkLabel(string label, GameObject go)
        {
            if (string.IsNullOrWhiteSpace(label)) return true;
            if (label == "Button") return true;
            if (go != null && (label == go.name
                || label == LabelExtractor.CleanGoName(go.name))) return true;
            return LabelExtractor.ContainsJapanese(label);
        }

        /// <summary>
        /// True when the two transforms refer to the same UI control: equal,
        /// or one is an ancestor of the other (a button often wraps the image
        /// the VC field points at, or vice versa).
        /// </summary>
        private static bool IsSameOrRelated(Transform a, Transform b)
        {
            if (a == null || b == null) return false;
            if (a == b) return true;
            return a.IsChildOf(b) || b.IsChildOf(a);
        }

        private bool IsChildOfSlider(GameObject go, GameObject root)
        {
            try
            {
                var parentSliders = root.GetComponentsInChildren<Slider>(true);
                if (parentSliders == null) return false;

                foreach (var slider in parentSliders)
                {
                    if (slider == null) continue;
                    if (go.transform.IsChildOf(slider.transform))
                        return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Finds the currently selected tab's label text in the dialog.
        /// Supports both YgomTabButton and Htjson tab bars (sibling btn GOs
        /// where the selected tab has interactable=False).
        /// </summary>
        private string GetActiveTabName(GameObject root)
        {
            // Try YgomTabButton first
            try
            {
                var tabButtons = root.GetComponentsInChildren<Il2CppYgomSystem.UI.YgomTabButton>(true);
                if (tabButtons != null && tabButtons.Length > 0)
                {
                    foreach (var tb in tabButtons)
                    {
                        if (tb == null || !tb.isSelected) continue;
                        var label = tb.selectLabel ?? tb.normalLabel;
                        if (label != null)
                        {
                            string text = LabelExtractor.StripRichText(label.text);
                            if (!string.IsNullOrEmpty(text) && !LabelExtractor.IsPlaceholderText(text))
                                return text;
                        }
                    }
                }
            }
            catch { }

            // Try Htjson tab bar: sibling "btn" GOs where selected = non-interactable
            try
            {
                foreach (var item in _items)
                {
                    if (item.Go == null || item.Go.name != "btn") continue;
                    var sel = item.Go.GetComponent<Selectable>();
                    if (sel == null || sel.interactable) continue;

                    // This is the non-interactable (selected) tab
                    string label = item.Label;
                    // Strip the ", selected tab" suffix we may have added
                    if (label.EndsWith(", selected tab"))
                        label = label.Substring(0, label.Length - ", selected tab".Length);
                    return label;
                }
            }
            catch { }

            return null;
        }

        /// <summary>
        /// Detects if a GO is a tab button. Checks for YgomTabButton component
        /// or the Htjson tab bar pattern (multiple sibling "btn" GOs in an "hl").
        /// </summary>
        private bool IsTabButton(GameObject go)
        {
            try
            {
                // Check for YgomTabButton
                var ygomTab = go.GetComponent<Il2CppYgomSystem.UI.YgomTabButton>();
                if (ygomTab == null)
                    ygomTab = go.GetComponentInParent<Il2CppYgomSystem.UI.YgomTabButton>();
                if (ygomTab != null)
                    return true;

                // Htjson tab pattern: GO named "btn" inside an "hl" parent
                // with multiple sibling "btn" GOs (tab bar layout)
                if (go.name != "btn") return false;
                var parent = go.transform.parent;
                if (parent == null || parent.name != "hl") return false;

                int btnCount = 0;
                for (int i = 0; i < parent.childCount; i++)
                {
                    if (parent.GetChild(i).name == "btn")
                        btnCount++;
                }
                return btnCount >= 3; // At least 3 tab-like siblings
            }
            catch { }
            return false;
        }

        private string GetGameObjectPath(GameObject go)
        {
            try
            {
                string path = go.name;
                var t = go.transform.parent;
                int depth = 0;
                while (t != null && depth < 6)
                {
                    path = t.name + "/" + path;
                    t = t.parent;
                    depth++;
                }
                return path;
            }
            catch
            {
                return go.name;
            }
        }

        /// <summary>
        /// Gets the manager's own gameObject — includes ALL stacked dialogs.
        /// Used as fallback when the top VC is an empty overlay.
        /// </summary>
        private GameObject GetManagerRoot(string managerName)
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return null;

                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue(managerName, out mgr)) return null;
                return mgr?.gameObject;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Gets the top ViewController's gameObject from a named manager.
        /// Unlike GetManagerRoot, this returns only the active dialog — not the
        /// entire manager hierarchy. Critical for layered dialogs (e.g.
        /// TutorialDuelMessage on top of Mission).
        /// </summary>
        private GameObject GetTopVcRoot(string managerName)
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return null;

                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue(managerName, out mgr)) return null;
                if (mgr == null) return null;

                var topVc = mgr.GetStackTopViewController();
                if (topVc?.gameObject == null) return null;

                return topVc.gameObject;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Gets the instance ID of the top ViewController in a named manager.
        /// Used to detect stacked dialog changes (same name, different instance).
        /// </summary>
        private int GetTopVcInstanceId(string managerName)
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return -1;

                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue(managerName, out mgr)) return -1;
                if (mgr == null) return -1;

                var topVc = mgr.GetStackTopViewController();
                if (topVc?.gameObject == null) return -1;

                return topVc.gameObject.GetInstanceID();
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>
        /// Gets the top ViewController component from a named manager.
        /// Used for calling SendBack() to dismiss dialogs.
        /// </summary>
        private Il2CppYgomSystem.UI.ViewController GetTopVc(string managerName)
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return null;

                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue(managerName, out mgr)) return null;
                if (mgr == null) return null;

                return mgr.GetStackTopViewController();
            }
            catch
            {
                return null;
            }
        }

        #endregion

        #region Input

        private void ProcessInput()
        {
            PollBoostActivationLabel();
            if (InputManager.TryConsumeKeyDown(KeyCode.V) && _focusIndex >= 0 && _focusIndex < _items.Count
                && _items[_focusIndex].ReadDetails != null)
            {
                _items[_focusIndex].ReadDetails();
                return;
            }
            if (_characterSelectionBusy) return;
            // Text mode: no buttons, just text — Enter/Space to dismiss
            if (_textMode)
            {
                if (InputManager.TryConsumeKeyDown(KeyCode.Return)
                    || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter)
                    || InputManager.TryConsumeKeyDown(KeyCode.Space))
                {
                    DismissDialog();
                    return;
                }
                if (InputManager.TryConsumeKeyDown(KeyCode.Tab))
                {
                    if (!string.IsNullOrEmpty(_lastDialogText))
                        ScreenReader.Say(_lastDialogText);
                    return;
                }
                return;
            }

            if (_items.Count == 0)
            {
                if (InputManager.TryConsumeKeyDown(KeyCode.Space))
                {
                    _scanned = false;
                    _scanDelay = 0.1f;
                    _scanAttempts = 0;
                    ScreenReader.Say(Loc.Get("screen_rescan"));
                }
                else if (InputManager.TryConsumeKeyDown(KeyCode.Escape)
                    || InputManager.TryConsumeKeyDown(KeyCode.Backspace))
                {
                    DismissDialog();
                }
                return;
            }

            if (InputManager.TryConsumeListBoundary(_items.Count, out int boundaryIndex))
            {
                _focusIndex = boundaryIndex;
                AnnounceCurrentItem();
                return;
            }

            if (InputManager.TryConsumeKeyDownOrRepeat(KeyCode.UpArrow))
            {
                _focusIndex--;
                if (_focusIndex < 0) _focusIndex = _items.Count - 1;
                AnnounceCurrentItem();
            }
            else if (InputManager.TryConsumeKeyDownOrRepeat(KeyCode.DownArrow))
            {
                _focusIndex++;
                if (_focusIndex >= _items.Count) _focusIndex = 0;
                AnnounceCurrentItem();
            }
            else if (InputManager.TryConsumeKeyDownOrRepeat(KeyCode.LeftArrow))
            {
                AdjustSlider(-1);
            }
            else if (InputManager.TryConsumeKeyDownOrRepeat(KeyCode.RightArrow))
            {
                AdjustSlider(1);
            }
            else if (InputManager.TryConsumeKeyDown(KeyCode.Return)
                || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter))
            {
                // Headers are non-interactive — skip to next item
                if (_focusIndex >= 0 && _focusIndex < _items.Count
                    && _items[_focusIndex].Type == ItemType.Header)
                {
                    _focusIndex++;
                    if (_focusIndex >= _items.Count) _focusIndex = 0;
                    AnnounceCurrentItem();
                }
                else
                {
                    ActivateCurrentItem();
                }
            }
            else if (InputManager.TryConsumeKeyDown(KeyCode.Tab))
            {
                if (_focusIndex >= 0 && _focusIndex < _items.Count
                    && (_items[_focusIndex].LiveLabel != null || _items[_focusIndex].Type == ItemType.Information))
                {
                    AnnounceCurrentItem();
                    return;
                }
                // Re-read dialog text from the active dialog VC
                var root = GetTopVcRoot(_activeManager);
                if (root != null)
                {
                    var support = DominationMapPolicy.Page(GetTopVcRoot("content")?.name)
                        ? ReadDominationSupport(root) : null;
                    string text = support == null ? ReadDialogText(root) : Loc.Get("domination_support_help", support);
                    if (!string.IsNullOrEmpty(text))
                        ScreenReader.Say(text);
                    else
                        AnnounceCurrentItem();
                }
            }
            else if (InputManager.TryConsumeKeyDown(KeyCode.Space))
            {
                _scanned = false;
                _scanDelay = 0.5f;
                _scanAttempts = 0;
            }
        }

        #endregion

        #region Actions

        private void AnnounceCurrentItem(bool queued = false)
        {
            if (_focusIndex < 0 || _focusIndex >= _items.Count) return;

            var item = _items[_focusIndex];

            if (!LabelExtractor.IsAlive(item.Go))
            {
                _items.RemoveAt(_focusIndex);
                if (_focusIndex >= _items.Count) _focusIndex = Math.Max(0, _items.Count - 1);
                return;
            }

            int pos = _focusIndex + 1;
            if (item.SettingsTarget != null) RevealSettingsTarget(item.SettingsTarget);
            if (item.LiveLabel != null) item.Label = item.LiveLabel();
            int total = _items.Count;

            string msg;
            if (_compactClaimButton != null && item.Go == _compactClaimButton)
            {
                msg = item.Label;
            }
            else if (item.Type == ItemType.Header)
            {
                msg = Loc.Get("dialog_heading", item.Label, pos, total);
            }
            else if (item.Type == ItemType.Slider && item.SliderComponent != null)
            {
                int val = Mathf.RoundToInt(item.SliderComponent.value);
                int min = Mathf.RoundToInt(item.SliderComponent.minValue);
                int max = Mathf.RoundToInt(item.SliderComponent.maxValue);
                msg = item.SettingsTarget != null
                    ? Loc.Get("settings_slider_item", item.Label, val, min, max, pos, total)
                    : Loc.Get("dialog_slider_item", pos, total, val, min, max);
            }
            else
            {
                msg = Loc.Get("dialog_button_item", pos, total, item.Label);
            }

            if (queued)
                ScreenReader.SayQueued(msg);
            else
                ScreenReader.Say(msg);
        }

        private void AdjustSlider(int direction)
        {
            if (_focusIndex < 0 || _focusIndex >= _items.Count) return;

            var item = _items[_focusIndex];
            if (item.AdjustChoice != null)
            {
                item.AdjustChoice(direction);
                return;
            }
            if (item.Type != ItemType.Slider || item.SliderComponent == null)
                return;

            var slider = item.SliderComponent;
            if (item.SettingsTarget != null && (!slider.gameObject.activeInHierarchy
                || !slider.IsInteractable() || GetTopVcInstanceId(_activeManager) != item.Go.GetInstanceID())) return;
            float step = slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) / 20f;
            float newValue = Mathf.Clamp(
                slider.value + direction * step,
                slider.minValue,
                slider.maxValue);

            slider.value = newValue;

            int val = Mathf.RoundToInt(newValue);
            ScreenReader.Say(val.ToString());
        }

        private static bool IsPlayerNameDialog(GameObject root) =>
            root != null && PlayerNameDialogPolicy.IsMatch(root.name, AccessibleUiText.Read(root));

        private void ActivateCurrentItem()
        {
            if (_focusIndex < 0 || _focusIndex >= _items.Count) return;

            var item = _items[_focusIndex];
            if (item.Type == ItemType.Information)
            { ScreenReader.Say(item.Label); return; }

            if (!LabelExtractor.IsAlive(item.Go))
            {
                ScreenReader.Say(Loc.Get("dialog_click_error"));
                _items.RemoveAt(_focusIndex);
                if (_focusIndex >= _items.Count) _focusIndex = Math.Max(0, _items.Count - 1);
                return;
            }

            if (item.NativeAction != null)
            {
                try
                {
                    if (GetTopVcInstanceId(_activeManager) != item.Go.GetInstanceID()) return;
                    item.NativeAction();
                }
                catch (Exception ex)
                {
                    MelonLogger.Msg($"[CharacterSelect] activation failed: {ex.Message}");
                    ScreenReader.Say(Loc.Get("dialog_click_error"));
                }
                return;
            }

            if (item.Go.name == "WrapInputField(Clone)" && IsPlayerNameDialog(_dialogRoot))
            {
                var input = item.Go.GetComponentInChildren<InputField>(false);
                if (input != null && input.interactable)
                {
                    var root = _dialogRoot;
                    int instance = _lastDialogInstanceId;
                    AccessibleTextEditor.Open(input, true,
                        () => root != null && root == _dialogRoot
                            && GetTopVcInstanceId(_activeManager) == instance,
                        () => ScanDialog(focusNameConfirmation: true));
                    return;
                }
            }

            var itemSelectable = GetNearestSelectable(item.Go);
            if (item.UnavailableReason != null)
            {
                string reason = item.UnavailableReason();
                if (!string.IsNullOrWhiteSpace(reason)) { ScreenReader.Say(reason); return; }
            }
            if (!DialogControlPolicy.CanActivate(
                itemSelectable != null,
                itemSelectable?.interactable == true))
            {
                ScreenReader.Say(Loc.Get("dialog_click_error"));
                return;
            }

            // If TutorialArrow is on top, route through its ipclick handler.
            // The tutorial system requires clicks to go through the arrow's
            // routing — direct clicks on the target button don't register.
            if (IsTutorialArrowOnTop() && ActivateViaTutorialArrow(item.Label))
                return;

            try
            {
                TrackLegacyMissionClaim(item);
                MelonLogger.Msg($"[Dialog] Activating: {item.Label} ({item.Go.name})");

                // Diagnostics: log interactable state and toggle status at activation time
                var selectable = itemSelectable;
                if (selectable != null)
                    MelonLogger.Msg($"[Dialog]   Selectable interactable={selectable.interactable}");
                else
                    MelonLogger.Msg($"[Dialog]   No Selectable component on button GO");

                var btn = item.Go.GetComponent<Button>();
                if (btn != null)
                    MelonLogger.Msg($"[Dialog]   Button component: interactable={btn.interactable}, onClick listeners={btn.onClick.GetPersistentEventCount()}");

                // Check for any Toggle on or near this button
                var toggle = item.Go.GetComponent<Toggle>();
                if (toggle != null)
                    MelonLogger.Msg($"[Dialog]   Toggle on button: isOn={toggle.isOn}, interactable={toggle.interactable}");
                var parentToggle = item.Go.GetComponentInParent<Toggle>();
                if (parentToggle != null)
                    MelonLogger.Msg($"[Dialog]   Parent Toggle: isOn={parentToggle.isOn}, interactable={parentToggle.interactable}");

                // Special case: Privacy Notice "I've confirmed" button has no click
                // handlers — must call PolicySettingsDialogViewController.OnConfirm() directly
                if (TryActivateSpecialDialog(item))
                    return;

                var eventData = new UnityEngine.EventSystems.PointerEventData(
                    UnityEngine.EventSystems.EventSystem.current);

                // Strategy 1: Htjson ButtonWidget — fire full click cycle on its YgomButton
                bool activated = false;
                var buttonWidget = item.Go.GetComponentInParent<Il2CppYgomSystem.Htjson.ButtonWidget>();
                if (buttonWidget != null)
                {
                    var ygomBtn = buttonWidget.button;
                    if (ygomBtn != null && ygomBtn.gameObject != null
                        && IsControlInteractable(ygomBtn.gameObject))
                    {
                        if (_chronicleExchangeRoot != null && item.Go.name == "btn"
                            && item.Go.transform.IsChildOf(_chronicleExchangeRoot.transform)
                            && AccessibleUiPolicy.ConfirmationAction(item.Label) == "confirm")
                            ChronicleReceiptFlow.Begin(_chronicleExchangeRoot);
                        MelonLogger.Msg($"[Dialog] Htjson ButtonWidget, clicking YgomButton on {ygomBtn.gameObject.name}");
                        var btnGo = ygomBtn.gameObject;
                        UnityEngine.EventSystems.ExecuteEvents.Execute(
                            btnGo, eventData,
                            UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(
                            btnGo, eventData,
                            UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(
                            btnGo, eventData,
                            UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                        activated = true;
                    }
                }

                // Strategy 2: Htjson CheckBoxWidget — OnPointerClick dispatches to receiver
                if (!activated)
                {
                    var checkBox = item.Go.GetComponent<Il2CppYgomSystem.Htjson.CheckBoxWidget>();
                    if (checkBox != null)
                    {
                        MelonLogger.Msg($"[Dialog] Htjson CheckBoxWidget on {item.Go.name}");
                        checkBox.OnPointerClick(eventData);
                        activated = true;
                    }
                }

                // Strategy 2c: TextArea with sibling ButtonSet — Htjson link handler.
                // SetButtonLink binds webapi URLs as runtime onClick listeners on
                // the ButtonSet, not the TextArea. The TextArea's Button has 0
                // persistent listeners so onClick.Invoke() is a no-op on it.
                if (!activated && item.Go.name == "TextArea" && btn != null
                    && btn.onClick.GetPersistentEventCount() == 0)
                {
                    var itemParent = item.Go.transform.parent;
                    if (itemParent != null)
                    {
                        var siblingBtnSet = itemParent.Find("ButtonSet");
                        if (siblingBtnSet != null)
                        {
                            var btnSetButton = siblingBtnSet.GetComponent<Button>();
                            if (btnSetButton != null
                                && btnSetButton.interactable
                                && btnSetButton.onClick != null)
                            {
                                MelonLogger.Msg($"[Dialog] TextArea -> sibling ButtonSet onClick.Invoke");
                                btnSetButton.onClick.Invoke();
                                activated = true;
                            }
                        }
                    }
                }

                // Strategy 3: Button.onClick.Invoke — works for runtime-added
                // listeners (Htjson buttons) where ExecuteEvents fails.
                // Guard on btn.interactable: genuinely disabled game buttons (e.g. NEXT
                // before settings are configured) must not be bypassed this way.
                if (!activated && btn != null && btn.interactable)
                {
                    MelonLogger.Msg($"[Dialog] Using Button.onClick.Invoke()");
                    btn.onClick.Invoke();
                    activated = true;
                }

                // Strategy 3b: Htjson ButtonSet / div — handler may be on a parent
                // container (e.g. Task0_0). Walk up and fire onClick on any Button.
                if (!activated && (item.Go.name == "ButtonSet" || item.Go.name == "div"))
                {
                    var parent = item.Go.transform.parent;
                    int depth = 0;
                    while (parent != null && depth < 4)
                    {
                        var parentBtn = parent.GetComponent<Button>();
                        if (parentBtn != null
                            && parentBtn.interactable
                            && parentBtn.onClick != null)
                        {
                            MelonLogger.Msg($"[Dialog] ButtonSet parent onClick.Invoke on {parent.gameObject.name}");
                            parentBtn.onClick.Invoke();
                            activated = true;
                            break;
                        }
                        parent = parent.parent;
                        depth++;
                    }
                }

                // Strategy 4: Full click cycle via ExecuteEvents as fallback
                if (!activated)
                {
                    UnityEngine.EventSystems.ExecuteEvents.Execute(
                        item.Go, eventData,
                        UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                    UnityEngine.EventSystems.ExecuteEvents.Execute(
                        item.Go, eventData,
                        UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                    UnityEngine.EventSystems.ExecuteEvents.Execute(
                        item.Go, eventData,
                        UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                }

                bool deckFilterTab = IsDeckFilter(_dialogRoot) && IsTabButton(item.Go);
                if (deckFilterTab)
                {
                    _deckFilterFocusGo = item.Go;
                    _deckFilterFocusRoot = _dialogRoot;
                }
                else if (item.DeferredActivationLabel)
                    QueueBoostActivationLabel(item);
                else
                    ScreenReader.Say(item.Label);

                // Schedule a post-activation rescan to detect stacked dialogs
                // (e.g. clicking "Privacy Notice" opens a new dialog on top)
                _postActivationRescanDelay = 1.5f;

                // Detect tab button activation — schedule content rescan.
                // Tab switching doesn't change the VC instance, so the
                // post-activation stacked-dialog check won't trigger.
                if (IsTabButton(item.Go))
                {
                    MelonLogger.Msg($"[Dialog] Tab button activated, scheduling content rescan");
                    _tabRescanDelay = 1.0f;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] Activate error: {ex.Message}");
                ScreenReader.Say(Loc.Get("dialog_click_error"));
            }
        }

        private static Selectable GetNearestSelectable(GameObject go)
        {
            if (go == null) return null;
            return go.GetComponent<Selectable>()
                ?? go.GetComponentInParent<Selectable>();
        }

        private static bool IsControlInteractable(GameObject go)
        {
            var selectable = GetNearestSelectable(go);
            return DialogControlPolicy.CanActivate(
                selectable != null,
                selectable?.interactable == true);
        }

        /// <summary>
        /// Handles dialogs where standard click simulation doesn't work.
        /// Returns true if this method handled the activation.
        /// </summary>
        private bool TryActivateSpecialDialog(DialogItem item)
        {
            bool guardedConfirm = false;
            try
            {
                if (PurchaseAccessibility.Activate(item.Go)) return true;

                // Privacy Notice: "I've confirmed" has no click handlers.
                // Must call PolicySettingsDialogViewController.OnConfirm() directly.
                if (item.Label == "I've confirmed")
                {
                    // Walk the dialog manager VC stack to find PolicySettingsDialogVC.
                    // FindObjectOfType fails for this IL2CPP type.
                    var policyVc = FindVcInStack<
                        Il2CppYgomGame.Settings.PolicySettingsDialogViewController>("dialog");
                    if (policyVc != null)
                    {
                        MelonLogger.Msg("[Dialog] Calling PolicySettingsDialogVC.OnConfirm()");
                        policyVc.OnConfirm();
                        ScreenReader.Say(item.Label);
                        return true;
                    }
                    MelonLogger.Msg("[Dialog] PolicySettingsDialogVC not found in stack, falling back to click");
                }

                // ConfirmDialogViewController (ticket exchange, card trader, etc.)
                // Both "btn" GOs share the same onClick handler, so Button.onClick.Invoke()
                // always triggers YES/TRADE. We need OnClickedNo() / OnClickedYes() directly.
                var confirmVc = FindVcInStack<
                    Il2CppYgomGame.Menu.ConfirmDialogViewController>("dialog");
                if (confirmVc != null)
                {
                    guardedConfirm = true;
                    // Determine which button by label
                    string action = AccessibleUiPolicy.ConfirmationAction(item.Label)
                        ?? AccessibleUiPolicy.SemanticAction(item.Go?.name);
                    if (action == null && item.Label?.Trim() == "變更")
                    {
                        var root = confirmVc.gameObject;
                        var selectable = GetNearestSelectable(item.Go);
                        if (root != null && root == _dialogRoot && root.activeInHierarchy
                            && GetTopVcInstanceId("dialog") == root.GetInstanceID()
                            && item.Go != null && item.Go.activeInHierarchy
                            && item.Go.transform.IsChildOf(root.transform)
                            && selectable?.IsInteractable() == true)
                        {
                            var trader = GetTopVc("sub")?.TryCast<Il2CppYgomGame.CardList.CardGetterViewController>();
                            if (trader?.gameObject?.activeInHierarchy != true)
                                trader = GetTopVc("content")?.TryCast<Il2CppYgomGame.CardList.CardGetterViewController>();
                            if (trader?.gameObject?.activeInHierarchy == true && (trader.selList?.Count ?? 0) > 0
                                && AccessibleUiPolicy.IsTraderFinishConfirmation(item.Label,
                                    trader.Mode.ToString(), confirmVc.title?.text, confirmVc.description?.text))
                                action = "confirm";
                        }
                    }
                    if (action == "cancel")
                    {
                        MelonLogger.Msg("[Dialog] ConfirmDialog: calling OnClickedNo()");
                        confirmVc.OnClickedNo();
                        ScreenReader.Say(item.Label);
                        return true;
                    }
                    else if (action == "confirm")
                    {
                        MelonLogger.Msg("[Dialog] ConfirmDialog: calling OnClickedYes()");
                        confirmVc.OnClickedYes();
                        ScreenReader.Say(item.Label);
                        return true;
                    }
                    // An unrecognized label must not fall through to generic
                    // onClick: this controller requires its Yes/No methods.
                    MelonLogger.Msg($"[Dialog] ConfirmDialog rejected unknown action: {item.Label}");
                    ScreenReader.Say(Loc.Get("ui_confirmation_unknown"));
                    return true;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] TryActivateSpecialDialog error: {ex.Message}");
                if (guardedConfirm)
                {
                    ScreenReader.Say(Loc.Get("dialog_click_error"));
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Walks the VC stack in a named manager and returns the first VC
        /// that can be cast to the requested type. Used when FindObjectOfType
        /// fails for IL2CPP types.
        /// </summary>
        private T FindVcInStack<T>(string managerName) where T : Il2CppSystem.Object
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return null;

                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue(managerName, out mgr)) return null;
                if (mgr == null) return null;

                int count = mgr.GetStackCount();
                MelonLogger.Msg($"[Dialog] Searching VC stack ({count} entries) for {typeof(T).Name}");

                for (int i = 0; i < count; i++)
                {
                    var vc = mgr.GetStackViewController(i);
                    if (vc == null) continue;

                    MelonLogger.Msg($"[Dialog]   Stack[{i}]: {vc.gameObject?.name} ({vc.GetIl2CppType()?.Name})");

                    var cast = vc.TryCast<T>();
                    if (cast != null)
                    {
                        MelonLogger.Msg($"[Dialog]   Found {typeof(T).Name} at stack index {i}");
                        return cast;
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] FindVcInStack error: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// Dismisses a text-only dialog. For TutorialDuelMessage, uses OnPointerClick
        /// to simulate a real tap — SendBack skips the tutorial advancement callback.
        /// For other dialogs, uses SendBack (proper VC dismiss), then falls back to
        /// click simulation on the dialog root.
        /// </summary>
        private void DismissDialog()
        {
            try
            {
                var topVc = GetTopVc(_activeManager);
                if (topVc != null)
                {
                    string vcName = topVc.gameObject?.name ?? "";

                    // TutorialDuelMessage must be dismissed via OnPointerClick, not
                    // SendBack. The tutorial system passes a callback via Open() that
                    // only fires on proper dismissal — SendBack bypasses it, leaving
                    // the tutorial (and stage advancement) stuck.
                    if (vcName == "TutorialDuelMessage")
                    {
                        MelonLogger.Msg("[Dialog] Dismissing TutorialDuelMessage via OnPointerClick");
                        var eventData = new UnityEngine.EventSystems.PointerEventData(
                            UnityEngine.EventSystems.EventSystem.current);
                        eventData.position = new Vector2(Screen.width / 2f, Screen.height / 2f);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(
                            topVc.gameObject, eventData,
                            UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                        return;
                    }

                    // Other dialogs: SendBack (proper ViewController dismiss)
                    MelonLogger.Msg($"[Dialog] Dismissing via SendBack on {vcName}");
                    topVc.SendBack();
                    return;
                }

                // Strategy 2: Click on the stored dialog root
                if (_dialogRoot != null)
                {
                    MelonLogger.Msg("[Dialog] Dismissing via click on dialog root");
                    var eventData = new UnityEngine.EventSystems.PointerEventData(
                        UnityEngine.EventSystems.EventSystem.current);
                    UnityEngine.EventSystems.ExecuteEvents.Execute(
                        _dialogRoot, eventData,
                        UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] DismissDialog error: {ex.Message}");
            }
        }

        #endregion

        #region TutorialArrow

        /// <summary>
        /// Checks if a TutorialArrow overlay is the top dialog VC.
        /// These overlays have no content but block interaction with dialogs underneath.
        /// </summary>
        private bool IsTutorialArrowOnTop()
        {
            try
            {
                var topGo = GetTopVcRoot(_activeManager);
                if (topGo == null) return false;
                string name = topGo.name;
                return name == "TutorialArrow" || name == "TutorialArrowPart";
            }
            catch { return false; }
        }

        /// <summary>
        /// Returns true when the dialog manager stack has a real VC below the
        /// top TutorialArrow overlay (stack depth >= 2).
        /// </summary>
        private bool HasDialogBeneathArrow()
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return false;
                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue("dialog", out mgr) || mgr == null) return false;
                return mgr.GetStackCount() >= 2;
            }
            catch { return false; }
        }

        /// <summary>
        /// Dismisses the TutorialArrow overlay via OnPointerClick at screen centre.
        /// After dismissal the underlying dialog VC becomes the new stack top and
        /// DialogHandler will re-scan it on the next vcChanged cycle.
        /// </summary>
        private void DismissTutorialArrowOverlay()
        {
            try
            {
                var topVc = GetTopVc(_activeManager);
                if (topVc == null) return;
                var arrowVc = topVc.TryCast<Il2CppYgomGame.Menu.TutorialArrowViewController>();
                if (arrowVc == null) return;
                var eventData = new UnityEngine.EventSystems.PointerEventData(
                    UnityEngine.EventSystems.EventSystem.current);
                eventData.position = new Vector2(Screen.width / 2f, Screen.height / 2f);
                arrowVc.OnPointerClick(eventData);
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] DismissTutorialArrowOverlay error: {ex.Message}");
            }
        }

        /// <summary>
        /// Routes a click through the TutorialArrow by tapping the arrow VC itself.
        /// Clicks the TutorialArrow's ipclick target directly. The tutorial system
        /// requires clicks to route through the arrow — but arrowVc.OnPointerClick
        /// silently fails when the click position doesn't hit the physicTarget.
        /// Calling ipclick handlers directly bypasses that position check.
        /// Returns false so ActivateCurrentItem still runs btn.onClick as backup.
        /// </summary>
        private bool ActivateViaTutorialArrow(string label)
        {
            try
            {
                var topVc = GetTopVc(_activeManager);
                if (topVc == null) return false;

                var arrowVc = topVc.TryCast<Il2CppYgomGame.Menu.TutorialArrowViewController>();
                if (arrowVc == null) return false;

                var ipclick = arrowVc.ipclick;
                if (ipclick == null || ipclick.Length == 0)
                {
                    MelonLogger.Msg("[Dialog] TutorialArrow has no ipclick handlers");
                    return false;
                }

                var eventData = new UnityEngine.EventSystems.PointerEventData(
                    UnityEngine.EventSystems.EventSystem.current);
                eventData.position = new Vector2(Screen.width / 2f, Screen.height / 2f);

                // Click ipclick handlers directly — bypasses arrow's position check
                for (int i = 0; i < ipclick.Length; i++)
                {
                    try
                    {
                        var handler = ipclick[i];
                        if (handler == null) continue;

                        var button = handler.TryCast<Il2CppYgomSystem.UI.YgomButton>();
                        if (button != null)
                        {
                            MelonLogger.Msg($"[Dialog] Clicking ipclick[{i}] YgomButton on {button.gameObject?.name ?? "?"}");
                            button.OnPointerClick(eventData);
                            ScreenReader.Say(label);
                            return false;
                        }

                        var mb = handler.TryCast<MonoBehaviour>();
                        if (mb?.gameObject != null)
                        {
                            MelonLogger.Msg($"[Dialog] Clicking ipclick[{i}] {mb.GetType().Name} on {mb.gameObject.name}");
                            UnityEngine.EventSystems.ExecuteEvents.Execute(
                                mb.gameObject, eventData,
                                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                            ScreenReader.Say(label);
                            return false;
                        }
                    }
                    catch (Exception ex)
                    {
                        MelonLogger.Msg($"[Dialog] ipclick[{i}] error: {ex.Message}");
                    }
                }

                MelonLogger.Msg("[Dialog] All ipclick handlers failed, falling through");
                return false;
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] ActivateViaTutorialArrow error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Dismisses a TutorialArrow overlay via OnPointerClick or fallback click.
        /// </summary>
        private void DismissTutorialArrow()
        {
            try
            {
                var topVc = GetTopVc(_activeManager);
                if (topVc?.gameObject == null) return;

                MelonLogger.Msg($"[Dialog] Dismissing TutorialArrow: {topVc.gameObject.name}");

                var arrowVc = topVc.TryCast<Il2CppYgomGame.Menu.TutorialArrowViewController>();
                if (arrowVc != null)
                {
                    // Use the proper click method with physicTarget + RegistPointerCurrentRaycast
                    Main.ClickArrowAtTarget(arrowVc);
                    return;
                }

                // Fallback: generic pointer click
                var fallbackData = new UnityEngine.EventSystems.PointerEventData(
                    UnityEngine.EventSystems.EventSystem.current);
                UnityEngine.EventSystems.ExecuteEvents.Execute(
                    topVc.gameObject, fallbackData,
                    UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog] DismissTutorialArrow error: {ex.Message}");
            }
        }

        #endregion

        #region Diagnostics

        /// <summary>
        /// Logs the VC type and full dialog stack for diagnostics.
        /// Helps identify unknown dialog types when debugging stuck screens.
        /// </summary>
        private static void LogDialogVcType(string goName)
        {
            try
            {
                var namedManager = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (namedManager == null) return;

                Il2CppYgomSystem.UI.ViewControllerManager mgr;
                if (!namedManager.TryGetValue("dialog", out mgr)) return;

                var topVc = mgr?.GetStackTopViewController();
                if (topVc == null) return;

                // Log the actual C# type of the VC
                string typeName = topVc.GetType()?.Name ?? "?";
                MelonLogger.Msg($"[Dialog][Type] {goName} -> VC type: {typeName}");

                // Check for TutorialArrow/Part overlay
                bool isArrow = goName == "TutorialArrow" || goName == "TutorialArrowPart";
                if (isArrow)
                {
                    var arrowVc = topVc.TryCast<Il2CppYgomGame.Menu.TutorialArrowViewController>();
                    if (arrowVc != null)
                    {
                        var ipclick = arrowVc.ipclick;
                        var target = arrowVc.physicTarget;
                        MelonLogger.Msg($"[Dialog][Type]   Arrow: ipclick={ipclick?.Length ?? 0}, physicTarget={target?.gameObject?.name ?? "null"}");

                        if (ipclick != null && ipclick.Length > 0)
                        {
                            for (int i = 0; i < ipclick.Length; i++)
                            {
                                try
                                {
                                    var handler = ipclick[i];
                                    if (handler == null) { MelonLogger.Msg($"[Dialog][Type]   ipclick[{i}]: null"); continue; }

                                    // IPointerClickHandler is an interface — cast through Il2CppObjectBase
                                    var il2cppObj = handler.TryCast<Il2CppSystem.Object>();
                                    string typeName2 = il2cppObj?.GetIl2CppType()?.Name ?? handler.GetType().Name;

                                    var mb = handler.TryCast<MonoBehaviour>();
                                    string goName2 = mb?.gameObject?.name ?? "no-GO";
                                    string goPath = "";
                                    if (mb?.gameObject != null)
                                    {
                                        var t = mb.gameObject.transform.parent;
                                        int d = 0;
                                        while (t != null && d < 4) { goPath = t.name + "/" + goPath; t = t.parent; d++; }
                                    }
                                    MelonLogger.Msg($"[Dialog][Type]   ipclick[{i}]: GO={goName2}, type={typeName2}, path={goPath}{goName2}");
                                }
                                catch (Exception ex2)
                                {
                                    MelonLogger.Msg($"[Dialog][Type]   ipclick[{i}]: error={ex2.Message}");
                                }
                            }
                        }
                    }
                }

                // Log the full dialog stack
                // Walk content manager too for context
                foreach (string mgrName in new[] { "dialog", "dialogbase", "content" })
                {
                    Il2CppYgomSystem.UI.ViewControllerManager m;
                    if (namedManager.TryGetValue(mgrName, out m))
                    {
                        var vc = m?.GetStackTopViewController();
                        if (vc?.gameObject != null)
                            MelonLogger.Msg($"[Dialog][Stack] {mgrName} = {vc.gameObject.name} (type: {vc.GetType()?.Name})");
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Msg($"[Dialog][Type] Error: {ex.Message}");
            }
        }

        #endregion
    }
}
