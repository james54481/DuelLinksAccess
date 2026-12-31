using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private static string LotteryParam(HtjsonNode node, string key)
            => node?.replaceParam != null && node.replaceParam.TryGetValue(key, out var value)
                ? value?.ToString() : null;

        private static string BoundLotteryMissionPath(Transform start, Transform stop)
        {
            for (var cur = start; cur != null && cur != stop; cur = cur.parent)
            {
                var node = cur.GetComponent<HtjsonNode>();
                foreach (string key in new[] { "%sublooppath%", "%datapath%" })
                {
                    string path = LotteryParam(node, key);
                    if (AnniversaryLotteryPolicy.IsMissionRow(path)) return path;
                }
            }
            return null;
        }

        // The game attaches the row path on an ancestor of TextArea/ButtonSet,
        // not necessarily on the controls themselves. Start at the confirmed
        // active Icon; exclude the unrelated, hidden gameplay-tab elements.
        private static (Transform Scope, Transform Reward, string Path)[] LotteryMissionNodes(GameObject root)
        {
            var rows = new List<(Transform Scope, Transform Reward, string Path)>();
            foreach (var button in root.GetComponentsInChildren<Button>(false))
            {
                if (button == null || button.gameObject.name != "Icon") continue;
                var frame = button.transform.parent;
                var reward = frame?.parent;
                var item = reward?.parent;
                var scope = item?.parent;
                if (frame?.name != "Frame" || reward?.name != "ButtonSet"
                    || item?.name != "item" || scope?.name != "hl" || !scope.gameObject.activeInHierarchy) continue;
                string path = BoundLotteryMissionPath(button.transform, root.transform)
                    ?? BoundLotteryMissionPath(item.Find("TextArea"), root.transform);
                if (path == null) continue;
                rows.Add((scope, reward, path));
            }
            return rows.ToArray();
        }

        private static string LotteryDialogTitle(GameObject root, string body)
        {
            if (root == null || root.name != "HtjsonDialog" || string.IsNullOrEmpty(body)) return null;
            if (body.Contains("任務清單") && AnniversaryLotteryPolicy.IsMissionDialog(root.name, body, LotteryMissionNodes(root).Length != 0))
                return "任務清單";
            bool rewards = root.GetComponentsInChildren<HtjsonNode>(false)
                .Any(n => LotteryParam(n, "%basepath%") == AnniversaryLotteryPolicy.Rewards);
            return AnniversaryLotteryPolicy.IsRewardDialog(root.name, body, rewards) ? "福引抽獎獎勵" : null;
        }

        private static string LotteryNativeText(GameObject go)
        {
            var accessor = go.GetComponent<Il2CppYgomSystem.UI.YgomTextAccessor>();
            return LabelExtractor.StripRichText(accessor?.text ?? go.GetComponent<Text>()?.text ?? "").Trim();
        }

        private void ApplyAnniversaryLotteryDialog(GameObject root, string title, string original)
        {
            if (title == null || root == null) return;
            try
            {
                var close = _items.Where(i => i.Go != null && i.Go.name == "btn" && i.Type == ItemType.Button
                    && (i.Label == "關閉" || i.Label == "Close")).ToArray();
                if (close.Length != 1) { AnnounceDialogText(original); return; }
                var rows = new List<DialogItem>();
                var nodes = root.GetComponentsInChildren<Transform>(false);
                DialogItem Info(GameObject go, string value)
                    => new DialogItem { Go = go, SettingsTarget = go, Type = ItemType.Information, Label = value };
                if (title == "任務清單")
                {
                    var missionNodes = LotteryMissionNodes(root);
                    var scopes = new List<Transform>();
                    var known = new HashSet<string>();
                    var period = new HashSet<string>();
                    foreach (var t in nodes)
                    {
                        string value = LotteryNativeText(t.gameObject);
                        if (value.Contains("截止") && value.Length < 80 && period.Add(value))
                            rows.Add(Info(t.gameObject, value));
                    }
                    foreach (var node in missionNodes)
                    {
                        string path = node.Path;
                        if (!known.Add(path)) continue;
                        var scope = node.Scope;
                        var reward = node.Reward;
                        string mission = LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(path + ".mission", "")).Trim();
                        string progress = LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(path + ".value", "")).Trim();
                        if (string.IsNullOrWhiteSpace(mission)) continue;
                        // Scope the visible number to the reward and enclosing row, never use an icon's inferred label.
                        string count = reward != null ? AnniversaryLotteryPolicy.UniqueQuantity(AccessibleUiText.ReadParts(reward.gameObject)) : null;
                        if (count == null) count = AnniversaryLotteryPolicy.UniqueQuantity(AccessibleUiText.ReadParts(scope.gameObject));
                        string label = mission + " " + progress;
                        if (count != null) label += " " + Loc.Get("anniversary_lottery_mission_tickets", count);
                        // Keep the original reward info actuator when one already exists.
                        var icon = _items.FirstOrDefault(i => i.Go != null && i.Go.name == "Icon"
                            && i.Go.transform.IsChildOf(scope) && i.Type == ItemType.Button);
                        if (icon != null)
                        {
                            icon.Label = label;
                            icon.SettingsTarget = scope.gameObject;
                            rows.Add(icon);
                        }
                        else rows.Add(Info(scope.gameObject, label));
                        scopes.Add(scope);
                    }
                    if (scopes.Count == 0) { AnnounceDialogText(original); return; }
                    foreach (var t in nodes)
                    {
                        string value = LotteryNativeText(t.gameObject);
                        if (value.StartsWith("※完成任務時自動發送獎勵", StringComparison.Ordinal))
                            rows.Add(Info(t.gameObject, value));
                    }
                    // Keep real controls outside the mission rows, besides the duplicated heading/close.
                    rows.InsertRange(0, _items.Where(i => i != close[0] && i.Type == ItemType.Button
                        && i.Go != null && i.Go.GetComponentInParent<Scrollbar>() == null
                        && !scopes.Any(scope => i.Go.transform.IsChildOf(scope))).ToArray());
                }
                else
                {
                    var seen = new HashSet<GameObject>();
                    int rates = 0;
                    foreach (var t in nodes)
                    {
                        if (!seen.Add(t.gameObject) || t.gameObject.GetComponentInParent<Scrollbar>() != null) continue;
                        bool scroll = false;
                        for (var parent = t.parent; parent != null && parent != root.transform; parent = parent.parent)
                            if (parent.name == "ScrollContent") { scroll = true; break; }
                        if (!scroll) continue;
                        foreach (string text in EventDetailText.Paragraphs(LotteryNativeText(t.gameObject)))
                        {
                            if (LabelExtractor.IsPlaceholderText(text)) continue;
                            if (AnniversaryLotteryPolicy.IsProbability(text))
                            {
                                rates++;
                                rows.Add(Info(t.gameObject, Loc.Get("anniversary_lottery_probability", text)));
                            }
                            else rows.Add(Info(t.gameObject, text));
                        }
                    }
                    // Native explanatory notes may sit below the scroll body.
                    foreach (var t in nodes)
                    {
                        string value = LotteryNativeText(t.gameObject);
                        if (!value.StartsWith("※", StringComparison.Ordinal) || rows.Any(i => i.Go == t.gameObject)) continue;
                        foreach (string line in EventDetailText.Paragraphs(value)) rows.Add(Info(t.gameObject, line));
                    }
                    if (rates == 0 || rows.Count <= rates) { AnnounceDialogText(original); return; }
                }
                rows.Add(close[0]);
                _items.Clear();
                _items.AddRange(rows);
                MelonLogger.Msg($"[AnniversaryLottery] {title} reading items={rows.Count}");
                foreach (var row in rows) MelonLogger.Msg("[AnniversaryLottery] " + row.Label);
            }
            catch (Exception ex)
            {
                MelonLogger.Msg("[AnniversaryLottery] dialog scan failed: " + ex.GetType().Name);
                AnnounceDialogText(original);
            }
        }
    }
}