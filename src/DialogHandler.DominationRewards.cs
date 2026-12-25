using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private GameObject _dominationRewardsRoot;
        private int _dominationRewardTab = -1;
        private float _dominationRewardPoll;

        private static string DominationRewardParam(GameObject go, string key)
        {
            var p = go?.GetComponent<HtjsonNode>()?.replaceParam;
            return p != null && p.TryGetValue(key, out var value) ? value?.ToString() : null;
        }
        private static (Selectable Control, string Label, int Id)[] DominationRewardTabs(GameObject root)
            => root == null || root.name != "HtjsonDialog" ? Array.Empty<(Selectable, string, int)>()
            : root.GetComponentsInChildren<Selectable>(false)
                .Where(control => control != null && control.gameObject.name == "btn"
                    && control.transform.parent?.name == "hl")
                .Select(control => (Control: control, Label: AccessibleUiText.ReadParts(control.gameObject)
                    .FirstOrDefault(part => DominationDetailPolicy.Tab(part) >= 0)))
                .Where(tab => tab.Label != null)
                .Select(tab => (tab.Control, tab.Label, DominationDetailPolicy.Tab(tab.Label))).ToArray();
        private static bool ValidDominationRewardTabs((Selectable Control, string Label, int Id)[] tabs)
            => tabs.Length == 2 && tabs[0].Id != tabs[1].Id && tabs.Count(tab => !tab.Control.interactable) == 1;
        private static bool IsDominationRewards(GameObject root)
            => ValidDominationRewardTabs(DominationRewardTabs(root)) && root.GetComponentsInChildren<HtjsonNode>(false)
                .Any(node => node != null && DominationRewardParam(node.gameObject, "%basepath%") == DominationDetailPolicy.Rewards);

        private static (string Path, GameObject Row) BoundDominationReward(GameObject control, GameObject root, int tab)
        {
            GameObject row = null;
            string path = null;
            // Follow the same Button -> native path lookup as the lottery list.
            // The row identity may be attached above the item wrapper.
            for (var t = control?.transform; t != null && t != root.transform && t.name != "ScrollContent"; t = t.parent)
            {
                if (t.name == "item") row ??= t.gameObject;
                foreach (string key in new[] { "%itempath%", "%datapath%", "%sublooppath%" })
                {
                    string value = DominationRewardParam(t.gameObject, key)?.TrimEnd('.');
                    if (DominationDetailPolicy.RewardRow(value, tab)) path ??= value;
                }
                if (row != null && path != null) break;
            }
            return (path, row);
        }

        private static string DominationRewardHeading(string groupPath)
        {
            foreach (string key in new[] { ".label", ".title", ".header", ".name", ".text" })
            {
                string value = (LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(groupPath + key, "")) ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(value) && !LabelExtractor.IsPlaceholderText(value)) return value;
            }
            return null;
        }

        private static bool ClickDominationRewardTab(Selectable control)
        {
            var rect = control?.transform.TryCast<RectTransform>();
            var system = EventSystem.current;
            if (control == null || rect == null || system == null || !control.gameObject.activeInHierarchy
                || !control.IsInteractable()) return false;
            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            system.RaycastAll(new PointerEventData(system) { position = point }, hits);
            return hits.Count > 0 && hits[0].gameObject != null && hits[0].gameObject.transform.IsChildOf(rect)
                && Main.ClickViaHardwareMouse(point, "domination reward tab", requireForeground: true);
        }

        private void PollDominationRewards()
        {
            if (!_scanned || _dominationRewardsRoot == null
                || Time.unscaledTime < _dominationRewardPoll
                || GetTopVcRoot("dialog") != _dominationRewardsRoot) return;
            _dominationRewardPoll = Time.unscaledTime + .2f;
            var tabs = DominationRewardTabs(_dominationRewardsRoot);
            if (!ValidDominationRewardTabs(tabs)) return;
            int id = tabs.First(tab => !tab.Control.interactable).Id;
            if (id == _dominationRewardTab) return;
            // The game can switch the selected tab without a new dialog instance.
            _playerIconRefreshRoot = _dominationRewardsRoot;
            _scanned = false;
            _scanDelay = .35f;
            _scanAttempts = 0;
        }

        private void ApplyDominationRewards(GameObject root)
        {
            if (!IsDominationRewards(root)) return;
            var tabs = DominationRewardTabs(root).OrderBy(tab => tab.Id).ToArray();
            int current = tabs.First(tab => !tab.Control.interactable).Id;
            var controls = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var control in root.GetComponentsInChildren<Button>(true))
            {
                if (control == null || (control.name != "TextArea" && control.name != "ButtonSet")) continue;
                var entry = BoundDominationReward(control.gameObject, root, current);
                if (entry.Path == null || entry.Row == null) continue;
                if (!controls.TryGetValue(entry.Path, out var previous)
                    || (!previous.activeInHierarchy && entry.Row.activeInHierarchy)) controls[entry.Path] = entry.Row;
            }
            string tabPath = DominationDetailPolicy.Rewards + ".tab." + current + ".list";
            var groups = ClientWork.getListByJsonPath(tabPath, null);
            var rows = new List<(string Path, GameObject Row)>();
            if (groups != null)
            {
                for (int g = 0; g < groups.Count; ++g)
                {
                    string groupPath = tabPath + "." + g + ".items";
                    var items = ClientWork.getListByJsonPath(groupPath, null);
                    if (items == null) continue;
                    for (int i = 0; i < items.Count; ++i)
                    {
                        string path = groupPath + "." + i;
                        controls.TryGetValue(path, out var native);
                        rows.Add((path, native != null && native.activeInHierarchy ? native : null));
                    }
                }
            }
            // If ClientWork has not populated this tab, use exact visible bound rows.
            if (rows.Count == 0) rows.AddRange(controls.Where(entry => entry.Value.activeInHierarchy)
                .Select(entry => (entry.Key, entry.Value)));
            DebugLogger.Log(LogCategory.Handler, "DominationRewards",
                $"tab={current} nativeGroups={groups?.Count ?? 0} boundRows={controls.Count} listed={rows.Count}");
            bool switched = _dominationRewardsRoot == root && _dominationRewardTab != current;
            _dominationRewardsRoot = root;
            _dominationRewardTab = current;
            var close = _items.LastOrDefault(it => it.Type == ItemType.Button
                && (it.Label == "關閉" || string.Equals(it.Label, "Close", StringComparison.OrdinalIgnoreCase)));
            _items.Clear();
            foreach (var tab in tabs)
            {
                _items.Add(new DialogItem { Go = root, SettingsTarget = tab.Control.gameObject,
                    Label = Loc.Get(tab.Id == current ? "friend_tab_selected" : "domination_tab_unselected", tab.Label),
                    Type = ItemType.Button, NativeAction = () =>
                    {
                        if (GetTopVcRoot("dialog") != root) return;
                        if (!tab.Control.interactable)
                        { ScreenReader.Say(Loc.Get("friend_tab_selected", tab.Label)); return; }

                        if (!ClickDominationRewardTab(tab.Control))
                            ScreenReader.Say(Loc.Get("dialog_click_error"));
                        // Poll confirms the native tab actually changed before rebuilding.
                    } });
            }
            _focusIndex = current;
            foreach (var group in rows.GroupBy(row => DominationDetailPolicy.RewardGroup(row.Path)))
            {
                var first = group.FirstOrDefault(row => row.Row != null);
                GameObject groupObject = first.Row;
                if (first.Row != null)
                {
                    var scroll = first.Row.GetComponentInParent<ScrollRect>();
                    for (var up = first.Row.transform.parent; up != null && up != root.transform
                        && up != scroll?.content && up.name != "ScrollContent"; up = up.parent)
                    {
                        if (rows.Any(other => other.Row != null && DominationDetailPolicy.RewardGroup(other.Path) != group.Key
                            && other.Row.transform.IsChildOf(up))) break;
                        groupObject = up.gameObject;
                    }
                }
                string heading = groupObject?.GetComponentsInChildren<Il2CppYgomSystem.UI.YgomTextAccessor>(false)
                    .Where(text => text != null && !rows.Any(row => row.Row != null && text.transform.IsChildOf(row.Row.transform)))
                    .Select(text => LabelExtractor.StripRichText(text.text ?? "").Trim())
                    .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text) && !LabelExtractor.IsPlaceholderText(text))
                    ?? DominationRewardHeading(group.Key);
                if (heading != null)
                    _items.Add(new DialogItem { Go = root, SettingsTarget = groupObject, Label = heading, Type = ItemType.Header });
                foreach (var reward in group)
                {
                    var parts = AccessibleUiText.ReadParts(reward.Row);
                    string name = parts.FirstOrDefault(text => !LabelExtractor.IsPlaceholderText(text)
                        && !EventGachaPolicy.IsQuantity(text) && !text.StartsWith("×", StringComparison.Ordinal)
                        && !text.Equals("Info", StringComparison.OrdinalIgnoreCase))
                        ?? NativeRewardName.FromPath(reward.Path + ".id");
                    string count = DominationDetailPolicy.Count(parts, ClientWork.getLongByJsonPath(reward.Path + ".count", -1));
                    string label = string.IsNullOrWhiteSpace(name) ? Loc.Get("domination_reward_unnamed") : name;
                    if (count != null) label = Loc.Get("gacha_reward_quantity", label, count);
                    _items.Add(new DialogItem { Go = root, SettingsTarget = reward.Row,
                        Label = label, Type = ItemType.Information });
                    DebugLogger.Log(LogCategory.Handler, "DominationRewards", $"{reward.Path}: {label}; visible={reward.Row != null}");
                }
            }
            if (close != null) _items.Add(close);
            DebugLogger.Log(LogCategory.Handler, "DominationRewards", $"tab={current} rows={rows.Count} changed={switched}");
        }
    }
}