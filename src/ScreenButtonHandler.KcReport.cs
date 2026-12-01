using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.UI;
namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private GameObject _kcReportFocus;
        private string _kcReportSignature;
        private float _kcReportPollAt;
        private static bool IsKcReportPage(GameObject root)
        {
            try {
                var vc = root?.GetComponent<ViewController>();
                return vc?.Args != null && vc.Args.TryGetValue("src", out var src)
                    && (src?.ToString() ?? "").StartsWith("cwork://KcReportNew.", StringComparison.Ordinal);
            } catch { return false; }
        }
        private static GameObject KcReportBoard(GameObject root)
        {
            if (IsKcReportPage(root)) return root;
            if (root?.name != "DDGuide") return null;
            try {
                var managers = ViewControllerManager.namedManager;
                if (managers == null || !managers.TryGetValue("content", out var manager)) return null;
                int count = manager.GetStackCount();
                if (count < 2) return null;
                var board = manager.GetStackViewController(count - 2)?.gameObject;
                return board != null && board.activeInHierarchy && IsKcReportPage(board) ? board : null;
            } catch { return null; }
        }
        private void PollKcReport()
        {
            if (Time.unscaledTime < _kcReportPollAt) return;
            _kcReportPollAt = Time.unscaledTime + 0.4f;
            var board = KcReportBoard(_screenRoot);
            if (board == null) { _kcReportSignature = null; return; }
            string signature = string.Join("|", AccessibleUiText.ReadParts(board));
            if (_kcReportSignature != null && signature != _kcReportSignature) {
                if (_focusIndex >= 0 && _focusIndex < _items.Count) _kcReportFocus = _items[_focusIndex].Go;
                _tabRescanDelay = 0.25f;
            }
            _kcReportSignature = signature;
        }
        private void AddKcReportAccessibility(GameObject root)
        {
            var board = KcReportBoard(root);
            if (board == null) return;
            if (board != root) FindButtons(board);
            // Report banners are Htjson click handlers, not Selectables.
            // Scan the actual handlers rather than treating year headers as reports.
            if (board != root) {
                foreach (var node in board.GetComponentsInChildren<Il2CppYgomSystem.Htjson.HtjsonNode>(false)) {
                    var go = node.gameObject;
                    if (!InformationActive(go) || go.GetComponentInParent<Scrollbar>() != null) continue;
                    if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(go) != go) continue;
                    if (_items.Any(i => i.Go == go || (i.Go != null && i.Go.transform.IsChildOf(go.transform)))) continue;
                    string label = string.Join("，", AccessibleUiText.ReadParts(go));
                    if (string.IsNullOrWhiteSpace(label)) label = LabelExtractor.GetLabel(go);
                    if (string.IsNullOrWhiteSpace(label) || IsWeakLabel(label, go)) continue;
                    _items.Add(new ScreenItem { Go = go, Label = label, Type = ItemType.Button });
                    DebugLogger.Log(LogCategory.Handler, "KcReport", $"Report entry target={go.name} label={label}");
                }
            }
            _items.RemoveAll(i => i.Go != null && i.Go.GetComponentInParent<Scrollbar>() != null);
            foreach (var item in _items) {
                if (item.Go == null) continue;
                if (item.Go.name == "BackButton") { item.Label = Loc.Get("screen_back"); continue; }
                if (item.Go.name == "HomeButton") { item.Label = Loc.Get("deck_view_home"); continue; }
                var card = item.Go.GetComponentInChildren<Il2CppYgomGame.Htjson.CardWidget>(false);
                if (card != null && card.loaded && !ReferenceEquals(card.iid, null)
                    && card.iid.GetCategory().ToString() == "CARD") {
                    string name = CardFormatter.GetName(card.iid.GetMrk());
                    var scope = item.Go.transform.parent;
                    string rank = null;
                    for (int depth = 0; scope != null && scope != board.transform && depth < 4; depth++, scope = scope.parent) {
                        if (scope.GetComponentsInChildren<Il2CppYgomGame.Htjson.CardWidget>(false).Length > 1) break;
                        rank = AccessibleUiText.ReadParts(scope.gameObject).FirstOrDefault(t =>
                            System.Text.RegularExpressions.Regex.IsMatch(t, @"^第\s*\d+\s*名$"));
                        if (rank != null) break;
                    }
                    item.Label = rank == null ? name : rank + "，" + name;
                }
                if (item.Go.name == "btn" || (board != root && item.Go.transform.IsChildOf(board.transform))) {
                    var go = item.Go;
                    item.NativeAction = () => {
                        if (!LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return;
                        RevealArenaItem(go);
                        Canvas.ForceUpdateCanvases();
                        // Htjson binds expand/link callbacks to Button.onClick.
                        // Its pointer handler may only play the button sound.
                        var widget = go.GetComponentInParent<Il2CppYgomSystem.Htjson.ButtonWidget>();
                        var button = widget?.button ?? go.GetComponent<Button>();
                        var accordion = board.GetComponentsInChildren<AccordionLayoutElement>(false)
                            .FirstOrDefault(a => a.GetTargetButton() != null && button != null
                                && a.GetTargetButton() == button);
                        DebugLogger.Log(LogCategory.Handler, "KcReport",
                            $"Activate label={item.Label} target={go.name} widget={widget != null} button={button != null}");
                        if (accordion != null && button.IsInteractable()) {
                            DebugLogger.Log(LogCategory.Handler, "KcReport", $"Native accordion toggle before={accordion.isToggle}");
                            accordion.OnToggle();
                            _kcReportFocus = go; _tabRescanDelay = 0.6f;
                        } else if (button != null && button.interactable && button.gameObject.activeInHierarchy) {
                            button.onClick.Invoke();
                            _kcReportFocus = go; _tabRescanDelay = 0.35f;
                        } else if (DispatchInformationClick(go)) {
                            _kcReportFocus = go; _tabRescanDelay = 0.5f;
                        } else ScreenReader.Say(Loc.Get("screen_click_error"));
                    };
                }
            }
            // Native tabs can be omitted by the generic scanner when selected.
            foreach (var tab in board.GetComponentsInChildren<YgomTabButton>(false)) {
                string label = LabelExtractor.StripRichText((tab.selectLabel ?? tab.normalLabel)?.text ?? "").Trim();
                if (label != "第1階段" && label != "第2階段") continue;
                _items.RemoveAll(i => i.Go != null && (i.Go == tab.gameObject || i.Go.transform.IsChildOf(tab.transform)));
                _items.Insert(0, new ScreenItem { Go = tab.gameObject, Type = ItemType.Button,
                    Label = tab.isSelected ? Loc.Get("friend_tab_selected", label) : label,
                    LiveLabel = () => tab.isSelected ? Loc.Get("friend_tab_selected", label) : label,
                    NativeAction = () => {
                        if (tab.isSelected) { ScreenReader.Say(Loc.Get("friend_tab_selected", label)); return; }
                        if (DialogHandler.ClickDialogTab(tab.transform.TryCast<RectTransform>())) {
                            _kcReportFocus = tab.gameObject; _tabRescanDelay = 0.35f;
                        }
                    } });
            }
            if (board != root) {
                string title = AccessibleUiText.ReadParts(board).FirstOrDefault(t => t.Contains("KC") && t.Contains("列表"));
                if (title != null) _items.Insert(0, new ScreenItem { Go = board, Type = ItemType.Information, Label = title });
            }
            _kcReportSignature = string.Join("|", AccessibleUiText.ReadParts(board));
            DebugLogger.Log(LogCategory.Handler, "KcReport", $"board={board.name} root={root.name} items={_items.Count}");
        }
    }
}
