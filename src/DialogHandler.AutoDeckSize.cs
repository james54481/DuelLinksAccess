using System;
using System.Linq;
using UnityEngine;
using Il2CppYgomGame.Deck;
using Il2CppYgomGame.Menu;
using Il2CppYgomSystem.UI;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private GameObject _autoDeckConditionRoot;
        private bool _autoDeckConditionExpanded;
        private void PollAutoDeckConditions()
        {
            var root = GetTopVcRoot("dialog");
            var owner = root?.GetComponent<AutoDeckDialogViewController>();
            if (owner == null) { _autoDeckConditionRoot = null; return; }
            if (_autoDeckConditionRoot != root) {
                _autoDeckConditionRoot = root;
                _autoDeckConditionExpanded = owner.accOpened;
                return;
            }
            if (_autoDeckConditionExpanded == owner.accOpened) return;
            _autoDeckConditionExpanded = owner.accOpened;
            _autoDeckFocusTarget ??= owner.accElement?.GetTargetButton()?.gameObject;
            _tabRescanDelay = 0.7f;
            DebugLogger.Log(LogCategory.Handler, "AutoDeck", $"Conditions changed expanded={owner.accOpened}; refreshing native layout and focus");
        }

        private void ApplyAutoDeckSizePicker(GameObject root)
        {
            var picker = root.GetComponent<PullDownViewController>();
            if (picker == null || picker.entrys == null) return;
            AutoDeckDialogViewController owner = null;
            var managers = ViewControllerManager.namedManager;
            if (managers == null || !managers.TryGetValue("dialog", out var manager)) return;
            for (int i = manager.GetStackCount() - 2; i >= 0; i--) {
                owner = manager.GetStackViewController(i)?.TryCast<AutoDeckDialogViewController>();
                if (owner != null) break;
            }
            if (owner == null) return;
            _items.Clear();
            for (int i = 0; i < picker.entrys.Length; i++) {
                var entry = picker.entrys[i];
                if (entry == null || !entry.activeInHierarchy) continue;
                var numbers = AccessibleUiText.ReadParts(entry).Select(t => int.TryParse(t.Trim(), out int n) ? n : -1)
                    .Where(n => n >= owner.deckNumMin && n <= owner.deckNumMax).Distinct().ToArray();
                if (numbers.Length != 1) continue; // Ignore padding/template entries.
                int value = numbers[0];
                Func<string> label = () => {
                    string text = Loc.Get("deck_auto_size_option", value);
                    return value == owner.curDeckNum ? Loc.Get("deck_auto_selected", text) : text;
                };
                _items.Add(new DialogItem { Go = root, SettingsTarget = entry, Type = ItemType.Button,
                    Label = label(), LiveLabel = label, NativeAction = () => {
                        if (GetTopVcRoot("dialog") != root || !LabelExtractor.IsAlive(entry) || !entry.activeInHierarchy) return;
                        RevealSettingsTarget(entry);
                        Canvas.ForceUpdateCanvases();
                        _autoDeckFocusTarget = owner.deckNumText?.gameObject;
                        if (!ClickDialogTab(entry.transform.TryCast<RectTransform>())) {
                            _autoDeckFocusTarget = null;
                            ScreenReader.Say(Loc.Get("dialog_click_error"));
                        }
                    } });
            }
            if (picker.cancelButton != null && picker.cancelButton.gameObject.activeInHierarchy)
                _items.Add(new DialogItem { Go = root, Type = ItemType.Button, Label = Loc.Get("screen_back"),
                    NativeAction = () => { _autoDeckFocusTarget = owner.deckNumText?.gameObject; picker.OnBack(root); } });
            DebugLogger.Log(LogCategory.Handler, "AutoDeckSize", $"Native size choices={_items.Count - 1} current={owner.curDeckNum}");
        }
    }
}
