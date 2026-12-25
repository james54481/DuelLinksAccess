using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppYgomGame.Customize;
using Il2CppYgomSystem.UI;
using UnityEngine.EventSystems;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private AccessoriesListDialogViewController GetDeckAccessoryPicker(GameObject root)
        {
            if (root == null || GetTopVcRoot("content")?.name != "Customize") return null;
            var vc = root.GetComponent<AccessoriesListDialogViewController>();
            return vc != null && DeckAccessoryPolicy.Picker("Customize", vc.Mode.ToString()) ? vc : null;
        }

        internal static string DeckAccessoryName(bool sleeve, string id)
        {
            string name = ResolveAccessoryName(sleeve
                ? AccessoriesListDialogViewController.MODE.Sleeve
                : AccessoriesListDialogViewController.MODE.Mat, id);
            return DeckAccessoryPolicy.NameUsable(name, id)
                ? name : Loc.Get(sleeve ? "accessory_sleeve" : "accessory_mat", id);
        }

        private sealed class DeckAccessoryTabRequest
        {
            internal AccessoriesListDialogViewController Picker;
            internal RectTransform Target;
            internal AccessoriesListDialogViewController.FilterType Prior;
            internal float ScanAfter;
            internal float Deadline;
        }

        private DeckAccessoryTabRequest _deckAccessoryTabRequest;
        private RectTransform _deckAccessoryTabFocus;
        private GameObject _deckAccessoryTabRefreshRoot;
        private string _deckAccessoryTabFeedback;

        private static bool DeckAccessoryTabSelected(RectTransform tab)
        {
            var native = tab.GetComponent<YgomTabButton>();
            return native != null ? native.isSelected
                : tab.Find("Select")?.gameObject.activeInHierarchy == true;
        }

        private static string DeckAccessoryTabLabel(RectTransform tab, string name)
            => Loc.Get("deck_accessory_category_status", name,
                Loc.Get(DeckAccessoryTabSelected(tab) ? "settings_selected" : "settings_not_selected"));

        private void ActivateDeckAccessoryTab(AccessoriesListDialogViewController vc, RectTransform tab, string name)
        {
            if (vc == null || tab == null || !tab.gameObject.activeInHierarchy
                || GetTopVcRoot("dialog") != vc.gameObject) return;
            if (DeckAccessoryTabSelected(tab))
            {
                ScreenReader.Say(DeckAccessoryTabLabel(tab, name));
                return;
            }
            var prior = vc.nowFilter;
            var native = tab.GetComponent<YgomTabButton>();
            if (native != null && EventSystem.current != null)
            {
                if (!native.isVisible || !native.isActiveAndEnabled)
                { ScreenReader.Say(Loc.Get("dialog_click_error")); return; }
                // The same handler as a mouse activation also updates the
                // native selected tab, rather than firing only the callback.
                native.OnPointerClick(new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left });
            }
            else if (!ClickDialogTab(tab))
            {
                ScreenReader.Say(Loc.Get("dialog_click_error"));
                return;
            }
            float now = Time.unscaledTime;
            _deckAccessoryTabRequest = new DeckAccessoryTabRequest
            {
                Picker = vc, Target = tab, Prior = prior, ScanAfter = now + 0.15f, Deadline = now + 1.8f
            };
        }

        private bool PollDeckAccessoryTab()
        {
            var request = _deckAccessoryTabRequest;
            if (request == null) return false;
            var vc = request.Picker;
            var tab = request.Target;
            if (vc == null || tab == null || GetTopVcRoot("dialog") != vc.gameObject)
            {
                _deckAccessoryTabRequest = null;
                return false;
            }
            float now = Time.unscaledTime;
            bool selected = DeckAccessoryTabSelected(tab);
            bool changed = vc.nowFilter != request.Prior;
            if (now >= request.ScanAfter && changed && selected)
            {
                var list = vc.itemList;
                var bound = DeckAccessoryRows.Read(vc);
                string empty = vc.emptyText?.gameObject.activeInHierarchy == true ? vc.emptyText.text : null;
                bool emptyConfirmed = (list == null || list.Count == 0) && !string.IsNullOrWhiteSpace(empty);
                var nativeIds = new List<string>();
                if (list != null)
                    for (int i = 0; i < list.Count; i++) nativeIds.Add(list[i]);
                if (DeckAccessoryPolicy.TabReady(changed, selected, emptyConfirmed,
                    DeckAccessoryPolicy.Catalog(nativeIds, bound.Keys).Count > 0))
                {
                    _deckAccessoryTabRequest = null;
                    _deckAccessoryTabFocus = tab;
                    _deckAccessoryTabRefreshRoot = vc.gameObject;
                    _deckAccessoryTabFeedback = null;
                    _scanned = false;
                    _scanAttempts = 0;
                    _scanDelay = 0f;
                    return false;
                }
            }
            if (now < request.Deadline) return true;
            _deckAccessoryTabRequest = null;
            _deckAccessoryTabFocus = tab;
            _deckAccessoryTabRefreshRoot = vc.gameObject;
            _deckAccessoryTabFeedback = Loc.Get(changed && selected
                ? "deck_accessory_tab_loading" : "deck_accessory_tab_failed");
            _scanned = false;
            _scanDelay = 0f;
            return false;
        }

        private bool ApplyDeckAccessoryPicker(AccessoriesListDialogViewController vc)
        {
            var root = vc.gameObject;
            var content = vc.scrollRect?.content;
            if (content == null) return false;
            var source = vc.itemList;
            var observed = DeckAccessoryRows.Read(vc);
            var candidateIds = new List<string>();
            if (source != null)
                for (int i = 0; i < source.Count; i++) candidateIds.Add(source[i]);
            var ids = DeckAccessoryPolicy.Catalog(candidateIds, observed.Keys);
            int columns = vc.columnNum;
            bool full = ids.Count > 0 && columns > 0 && (ids.Count - 1) / columns + 1 == vc.rowNum;
            if (!full) ids.Clear();
            if (!full) ids.AddRange(observed.Keys);
            _items.RemoveAll(item => item.Go != null && item.Go.transform.IsChildOf(content));

            var entries = new List<DialogItem>();
            var tabParent = vc.tabParent;
            if (tabParent != null)
            {
                foreach (var tab in tabParent.GetComponentsInChildren<RectTransform>(false))
                {
                    if (!tab.name.StartsWith("Tab", StringComparison.Ordinal)
                        || !int.TryParse(tab.name.Substring(3), out _)) continue;
                    var selected = tab.Find("Select");
                    var normal = tab.Find("Normal");
                    string name = AccessibleUiText.Read((selected?.gameObject.activeInHierarchy == true
                        ? selected : normal)?.gameObject);
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    _items.RemoveAll(item => item.Go != null && item.Go.transform.IsChildOf(tab));
                    entries.Add(new DialogItem
                    {
                        // NativeAction is guarded against the top dialog's id,
                        // so the action owner is the dialog, not the tab child.
                        Go = root, Type = ItemType.Button, Label = name,
                        LiveLabel = () => DeckAccessoryTabLabel(tab, name),
                        NativeAction = () => ActivateDeckAccessoryTab(vc, tab, name)
                    });
                    if (_deckAccessoryTabFocus == tab) _focusIndex = entries.Count - 1;
                }
            }
            _deckAccessoryTabFocus = null;

            bool sleeve = vc.Mode == AccessoriesListDialogViewController.MODE.Sleeve;
            var filter = vc.nowFilter;
            for (int index = 0; index < ids.Count; index++)
            {
                string id = ids[index];
                int position = index;
                string name = DeckAccessoryName(sleeve, id);
                entries.Add(new DialogItem
                {
                    Go = root, Type = ItemType.Button, Label = name,
                    LiveLabel = () => vc.curAccessoryId == id ? Loc.Get("accessory_current", name) : name,
                    NativeAction = () =>
                    {
                        if (vc == null || GetTopVcRoot("dialog") != root
                            || vc.nowFilter != filter)
                        {
                            ScreenReader.Say(Loc.Get("dialog_click_error"));
                            return;
                        }
                        if (!DeckAccessoryRows.Read(vc).TryGetValue(id, out var button) && full)
                        {
                            // Reveal using the native list, then revalidate the
                            // button's real bound id before dispatching its click.
                            int columnsNow = Math.Max(1, vc.columnNum);
                            int lastRow = Math.Max(1, (ids.Count - 1) / columnsNow);
                            vc.scrollRect.StopMovement();
                            vc.scrollRect.verticalNormalizedPosition =
                                1f - Mathf.Clamp01((float)(position / columnsNow) / lastRow);
                            vc.swapScroll?.Update();
                            DeckAccessoryRows.Read(vc).TryGetValue(id, out button);
                        }
                        if (button == null) { ScreenReader.Say(Loc.Get("deck_accessory_retry")); return; }
                        button.onClick.Invoke();
                    }
                });
            }
            if (ids.Count == 0)
            {
                string text = vc.emptyText?.gameObject.activeInHierarchy == true ? vc.emptyText.text : null;
                entries.Add(new DialogItem { Go = root, Type = ItemType.Information,
                    Label = string.IsNullOrWhiteSpace(text) ? Loc.Get("deck_accessory_retry") : text.Trim() });
            }
            if (_deckAccessoryTabRefreshRoot == root && _deckAccessoryTabFeedback == null)
            {
                string empty = vc.emptyText?.gameObject.activeInHierarchy == true ? vc.emptyText.text : null;
                if (ids.Count == 0 && !string.IsNullOrWhiteSpace(empty))
                    _deckAccessoryTabFeedback = empty.Trim();
                else if (full)
                    _deckAccessoryTabFeedback = Loc.Get(sleeve
                        ? "deck_accessory_sleeve_total" : "deck_accessory_mat_total", ids.Count);
            }
            _items.InsertRange(0, entries);
            DebugLogger.Log(LogCategory.Handler, "DeckAccessories",
                $"Picker: {vc.Mode}/{filter}, native list {candidateIds.Count}, bound {observed.Count}, exposed {ids.Count}, complete={full}");
            return true;
        }
    }
}
