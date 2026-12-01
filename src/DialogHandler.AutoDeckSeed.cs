using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using Il2CppYgomGame.Deck;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private GameObject _autoSeedFocus;
        private GameObject _autoSeedRoot;
        private string _autoSeedSignature;
        private float _autoSeedPollAt;
        private static string AutoSeedSignature(SelCardDialogViewController vc) => vc == null ? ""
            : vc.setupDone + ":" + string.Join(",", vc.cards == null ? Array.Empty<int>() : vc.cards.Select(c => c?.Mrk ?? 0));
        private void PollAutoDeckSeed()
        {
            if (Time.unscaledTime < _autoSeedPollAt) return;
            _autoSeedPollAt = Time.unscaledTime + 0.3f;
            var root = GetTopVcRoot("dialog");
            var vc = root?.GetComponent<SelCardDialogViewController>();
            if (vc == null) { _autoSeedRoot = null; return; }
            string signature = AutoSeedSignature(vc);
            if (_autoSeedRoot == root && _autoSeedSignature != signature) {
                if (_autoSeedFocus == null && _focusIndex >= 0 && _focusIndex < _items.Count)
                    _autoSeedFocus = _items[_focusIndex].SettingsTarget;
                _tabRescanDelay = 0.4f;
            }
            _autoSeedRoot = root; _autoSeedSignature = signature;
        }
        private void ApplyAutoDeckSeed(GameObject root)
        {
            var vc = root.GetComponent<SelCardDialogViewController>();
            if (vc == null) return;
            _items.Clear();
            _items.Add(new DialogItem { Go = root, Type = ItemType.Information, Label = Loc.Get("auto_seed_help") });
            if (vc.cards != null) foreach (var card in vc.cards) {
                if (card == null || !card.gameObject.activeInHierarchy || card.Mrk <= 0 || card.toggle == null) continue;
                int mrk = card.Mrk;
                Func<string> label = () => {
                    string text = CardFormatter.FormatCompact(card.Mrk);
                    if (card.IsPopular) text = Loc.Get("auto_seed_popular", text);
                    return Loc.Get(card.IsSelected ? "deck_auto_selected" : "deck_auto_not_selected", text);
                };
                var item = new DialogItem { Go = root, SettingsTarget = card.toggle.gameObject, Type = ItemType.Button,
                    Label = label(), LiveLabel = label, ReadDetails = () => {
                        if (GetTopVcRoot("dialog") == root && card.Mrk == mrk) ScreenReader.Say(CardFormatter.FormatVerbose(mrk));
                    } };
                item.NativeAction = () => {
                    if (GetTopVcRoot("dialog") != root || !vc.setupDone || card.Mrk != mrk || !card.toggle.IsInteractable()) return;
                    var data = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(card.toggle.gameObject, data, ExecuteEvents.pointerClickHandler);
                    QueueBoostActivationLabel(item);
                };
                _items.Add(item);
            }
            AddAutoSeedAction(root, vc.updateButton?.gameObject, Loc.Get("auto_seed_refresh"), () => {
                if (!vc.setupDone || vc.updateButton == null || !vc.updateButton.IsInteractable()) return;
                _autoSeedFocus = vc.updateButton.gameObject;
                vc.UpdateClicked(); _tabRescanDelay = 0.6f;
            });
            var manual = root.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(b => b.name == "SelectButton");
            AddAutoSeedAction(root, manual?.gameObject, manual == null ? "" : LabelExtractor.GetLabel(manual.gameObject), () => vc.SelectClicked());
            AddAutoSeedAction(root, vc.createButton?.gameObject, vc.createButton == null ? "" : LabelExtractor.GetLabel(vc.createButton.gameObject), () => {
                if (!vc.setupDone || vc.createButton == null || !vc.createButton.IsInteractable()) {
                    ScreenReader.Say(Loc.Get("auto_seed_required")); return;
                }
                vc.CreateClicked();
            });
            var close = root.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(b => b.name == "CloseButton");
            AddAutoSeedAction(root, close?.gameObject, close == null ? "" : LabelExtractor.GetLabel(close.gameObject), () => vc.CloseClicked());
            _autoSeedRoot = root; _autoSeedSignature = AutoSeedSignature(vc);
            DebugLogger.Log(LogCategory.Handler, "AutoDeckSeed", $"items={_items.Count} cards={_autoSeedSignature}");
        }
        private void AddAutoSeedAction(GameObject root, GameObject target, string label, Action action)
        {
            if (target == null || !target.activeInHierarchy) return;
            _items.Add(new DialogItem { Go = root, SettingsTarget = target, Type = ItemType.Button, Label = label,
                NativeAction = () => { if (GetTopVcRoot("dialog") == root && LabelExtractor.IsAlive(target) && target.activeInHierarchy) action(); } });
        }
    }
}
