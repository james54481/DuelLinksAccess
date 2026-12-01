using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.UI;
using Il2CppYgomSystem.Utility;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private GameObject _duelTrialsFocus;
        private static string DuelTrialsPath(GameObject go)
        {
            string fallback = null;
            for (var node = go?.transform; node != null; node = node.parent) {
                var data = node.GetComponent<HtjsonNode>()?.replaceParam;
                if (data == null) continue;
                foreach (var key in new[] { "%datapath%", "%sublooppath%", "%basepath%" })
                    if (data.TryGetValue(key, out var value) && (value?.ToString() ?? "").StartsWith("DuelChallenge.", StringComparison.Ordinal))
                    {
                        string path = value.ToString();
                        var row = System.Text.RegularExpressions.Regex.Match(path, @"^DuelChallenge\..*\.list\.\d+(?=\.|$)");
                        if (row.Success && !string.IsNullOrWhiteSpace(ClientWork.getStringByJsonPath(row.Value + ".title", "")))
                            return row.Value;
                        // Child nodes may expose only the page base path;
                        // keep looking for the actual row on their ancestors.
                        fallback ??= path;
                    }
            }
            return fallback;
        }
        private static bool IsDuelTrialsPage(GameObject root) => root != null
            && root.GetComponentsInChildren<HtjsonNode>(false).Any(n => DuelTrialsPath(n.gameObject) != null);

        private void AddDuelTrialsAccessibility(GameObject root)
        {
            if (!IsDuelTrialsPage(root)) return;
            _items.RemoveAll(i => i.Go != null && i.Go.GetComponentInParent<Scrollbar>() != null);
            // Some tutorial task rows have pointer receivers without Selectable.
            foreach (var node in root.GetComponentsInChildren<HtjsonNode>(false)) {
                var go = node.gameObject;
                if (!InformationActive(go)) continue;
                string path = DuelTrialsPath(go);
                if (path == null || string.IsNullOrWhiteSpace(ClientWork.getStringByJsonPath(path + ".title", ""))) continue;
                if (!_items.Any(i => i.Go == go))
                    _items.Add(new ScreenItem { Go = go, Type = ItemType.Button, Label = LabelExtractor.GetLabel(go) });
            }
            var rows = _items.Where(i => i.Go != null).Select(i => (Item:i, Path:DuelTrialsPath(i.Go)))
                .Where(x => x.Path != null && System.Text.RegularExpressions.Regex.IsMatch(x.Path, @"\.list\.\d+(\.data\.list\.\d+)?$"))
                .GroupBy(x => x.Path).ToArray();
            var rowTitles = rows.Select(r => ClientWork.getStringByJsonPath(r.Key + ".title", ""))
                .Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToArray();
            foreach (var row in rows) {
                string title = ClientWork.getStringByJsonPath(row.Key + ".title", "");
                if (string.IsNullOrWhiteSpace(title)) continue;
                // Loop containers can retain the last row's parameters. A valid
                // target must visibly contain this title and no other row title.
                var scopes = new System.Collections.Generic.List<GameObject>();
                foreach (var entry in row) {
                    var scopeGo = entry.Item.Go;
                    for (var p = scopeGo.transform; p != null && p != root.transform; p = p.parent) {
                        if (DuelTrialsPath(p.gameObject) != row.Key) break;
                        scopes.Add(p.gameObject);
                    }
                }
                var candidates = scopes.Distinct().Select(go => (Go:go, Text:AccessibleUiText.ReadParts(go)))
                    .Where(x => x.Text.Contains(title) && !rowTitles.Any(other => other != title && x.Text.Contains(other)))
                    .OrderByDescending(x => x.Text.Count).ThenByDescending(x => x.Go.GetComponentsInChildren<Transform>(false).Length)
                    .ToArray();
                if (candidates.Length == 0) {
                    foreach (var entry in row) _items.Remove(entry.Item);
                    DebugLogger.Log(LogCategory.Handler, "DuelTrials", $"Skipped ambiguous task title={title}");
                    continue;
                }
                var primary = row.First().Item;
                foreach (var entry in row) if (entry.Item != primary) _items.Remove(entry.Item);
                primary.Go = candidates[0].Go;
                string desc = ClientWork.getStringByJsonPath(row.Key + ".text", "");
                // ClientWork text can contain native card-name substitution
                // tags. Unity's rendered text already resolves those names.
                var rendered = AccessibleUiText.ReadParts(primary.Go);
                string resolvedDescription = rendered.FirstOrDefault(s => s != title
                    && !string.IsNullOrWhiteSpace(s) && !s.All(char.IsDigit)
                    && !s.Contains("截止", StringComparison.Ordinal));
                if (!string.IsNullOrWhiteSpace(resolvedDescription)) desc = resolvedDescription;
                string name = NativeRewardName.FromPath(row.Key + ".reward.id");
                int count = ClientWork.getIntByJsonPath(row.Key + ".reward.count", -1);
                string term = ClientWork.getStringByJsonPath(row.Key + ".term.text", "");
                primary.Label = string.Join("，", new[] { title, desc, term,
                    !string.IsNullOrWhiteSpace(name) && count > 0 ? Loc.Get("duel_trial_reward", name, count) : null }
                    .Where(s => !string.IsNullOrWhiteSpace(s)).Select(LabelExtractor.StripRichText));
                var go = primary.Go;
                DebugLogger.Log(LogCategory.Handler, "DuelTrials", $"Verified row={row.Key} target={go.name} label={primary.Label}");
                primary.NativeAction = () => {
                    if (!LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return;
                    RevealArenaItem(go); Canvas.ForceUpdateCanvases();
                    // These rows dispatch through their pointer receiver, not
                    // Unity Button.onClick (which can have no bound callback).
                    if (!DispatchInformationClick(go)) { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
                    _duelTrialsFocus = go; _tabRescanDelay = 0.5f;
                };
            }
            foreach (var item in _items) {
                var go = item.Go; if (go == null) continue;
                if (go.name == "BackButton") item.Label = Loc.Get("screen_back");
                if (go.name == "HomeButton") item.Label = Loc.Get("deck_view_home");
                if (go.name == "div" && DuelTrialsPath(go) == "DuelChallenge.task.data.banner") {
                    item.Label = Loc.Get("duel_trial_back_main");
                    item.NativeAction = GoBack;
                }
                string key = go.name switch { "Banner1" => "duel_trial_loan", "Banner2" => "duel_trial_quiz", "Banner3" => "duel_trial_practice", _ => null };
                if (key != null) {
                    item.Label = Loc.Get(key);
                    item.NativeAction = () => {
                        if (!LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return;
                        RevealArenaItem(go); Canvas.ForceUpdateCanvases();
                        if (!DispatchInformationClick(go)) ScreenReader.Say(Loc.Get("screen_click_error"));
                    };
                }
                if (go.name == "btn") {
                    var button = go.GetComponent<Button>();
                    var accordion = root.GetComponentsInChildren<AccordionLayoutElement>(false)
                        .FirstOrDefault(a => button != null && a.GetTargetButton() == button);
                    if (accordion != null) item.NativeAction = () => {
                        if (!LabelExtractor.IsAlive(go) || !go.activeInHierarchy || !button.IsInteractable()) return;
                        accordion.OnToggle(); _duelTrialsFocus = go; _tabRescanDelay = 0.6f;
                    };
                }
            }
            var vc = root.GetComponent<ViewController>();
            if (vc?.Args != null && vc.Args.TryGetValue("src", out var src)
                && src?.ToString() == "cwork://DuelChallenge.info.htjson")
                AddDuelTrialDetails(root);
            DebugLogger.Log(LogCategory.Handler, "DuelTrials", $"Accessible items={_items.Count}");
        }

        private void AddDuelTrialDetails(GameObject root)
        {
            var text = AccessibleUiText.ReadParts(root).Distinct().ToArray();
            foreach (var item in _items) {
                var go = item.Go;
                if (go == null) continue;
                if (go.name == "div" && DuelTrialsPath(go) == "DuelChallenge.task.data.banner") {
                    item.Label = Loc.Get("duel_trial_back_list");
                    item.NativeAction = GoBack;
                }
                if (go.name == "ButtonSet") {
                    string path = "DuelChallenge.info.data.reward";
                    string name = NativeRewardName.FromPath(path + ".id");
                    int count = ClientWork.getIntByJsonPath(path + ".count", -1);
                    // The native reward icon can carry its item ID directly.
                    if (string.IsNullOrWhiteSpace(name)) {
                        var parameters = go.GetComponent<HtjsonNode>()?.replaceParam;
                        if (parameters != null && parameters.TryGetValue("%id%", out var id)
                            && int.TryParse(id?.ToString(), out int itemId) && itemId > 0)
                            name = Il2CppYgomGame.Utility.ItemUtil.GetName(itemId);
                    }
                    if (count < 0) {
                        var amount = text.Select(t => System.Text.RegularExpressions.Regex.Match(t, @"[×x]\s*(\d+)\s*$"))
                            .FirstOrDefault(m => m.Success);
                        if (amount != null) int.TryParse(amount.Groups[1].Value, out count);
                    }
                    item.Label = Loc.Get("duel_trial_reward", name ?? Loc.Get("shop_unknown_item"),
                        count >= 0 ? count.ToString() : Loc.Get("ranked_unknown_quantity"));
                    item.Type = ItemType.Information;
                    item.NativeAction = null;
                }
            }
            var labels = _items.Select(i => i.Label).ToHashSet(StringComparer.Ordinal);
            int insert = 0;
            foreach (string part in text) {
                if (string.IsNullOrWhiteSpace(part) || part.All(char.IsDigit) || !labels.Add(part)
                    || part == "說明" || part == "Home" || part == "Back") continue;
                _items.Insert(insert++, new ScreenItem { Go = root, Type = ItemType.Information, Label = part });
            }
        }
    }
}
