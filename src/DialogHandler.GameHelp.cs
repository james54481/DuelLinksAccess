using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.UI;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private GameObject _helpFocusTarget;
        private static GameObject _knownGameHelpIndexRoot;
        private static bool IsGameHelpIndex(GameObject root)
        {
            if (root == null) return false;
            // Native article dialogs hide the index beneath them. Its active
            // text disappears, but its identity remains in the dialog stack.
            if (_knownGameHelpIndexRoot != null && root == _knownGameHelpIndexRoot) return true;
            var parts = AccessibleUiText.ReadParts(root);
            bool match = parts.Contains("文字搜尋") && parts.Contains("關於卡片") && parts.Contains("關於牌組");
            if (match) _knownGameHelpIndexRoot = root;
            return match;
        }
        private static bool IsGameHelpPage(GameObject root)
        {
            if (root == null) return false;
            if (IsGameHelpIndex(root)) return true;
            try {
                var managers = ViewControllerManager.namedManager;
                if (managers == null || !managers.TryGetValue("dialog", out var manager)) return false;
                int count = manager.GetStackCount();
                for (int i = 0; i < count - 1; i++)
                    if (IsGameHelpIndex(manager.GetStackViewController(i)?.gameObject)) return true;
            } catch { }
            return false;
        }
        private void ApplyGameHelp(GameObject root)
        {
            if (!IsGameHelpPage(root)) return;
            if (IsGameHelpIndex(root)) {
                foreach (var item in _items) {
                    var target = item.Go;
                    if (target == null || target.name != "iconbtn") continue;
                    var button = target.GetComponent<Button>();
                    var accordion = root.GetComponentsInChildren<AccordionLayoutElement>(false)
                        .FirstOrDefault(a => button != null && a.GetTargetButton() == button);
                    var widget = target.GetComponentInParent<ButtonWidget>();
                    string title = LabelExtractor.StripRichText(LabelExtractor.GetLabel(target))
                        .Trim().TrimStart('▼', '▲', ' ', '\u00a0');
                    item.Go = root;
                    item.SettingsTarget = target;
                    item.LiveLabel = () => {
                        bool? expanded = accordion != null ? accordion.isToggle : null;
                        if (!expanded.HasValue && widget?.buttonImage != null && widget.toggleSprite != null
                            && widget.normalSprite != null && widget.toggleSprite != widget.normalSprite) {
                            if (widget.buttonImage.sprite == widget.toggleSprite) expanded = true;
                            else if (widget.buttonImage.sprite == widget.normalSprite) expanded = false;
                        }
                        return expanded.HasValue ? Loc.Get(expanded.Value ? "game_help_expanded" : "game_help_collapsed", title)
                            : LabelExtractor.GetLabel(target);
                    };
                    item.Label = item.LiveLabel();
                    item.NativeAction = () => {
                        if (!LabelExtractor.IsAlive(target) || !target.activeInHierarchy || !button.IsInteractable()) return;
                        RevealSettingsTarget(target);
                        if (accordion != null) accordion.OnToggle();
                        else {
                            // Help uses ButtonWidget's toggle receiver rather
                            // than AccordionLayoutElement on some categories.
                            var data = new PointerEventData(EventSystem.current);
                            var clickTarget = widget?.button?.gameObject ?? target;
                            ExecuteEvents.Execute(clickTarget, data, ExecuteEvents.pointerDownHandler);
                            ExecuteEvents.Execute(clickTarget, data, ExecuteEvents.pointerUpHandler);
                            ExecuteEvents.Execute(clickTarget, data, ExecuteEvents.pointerClickHandler);
                        }
                        _helpFocusTarget = target;
                        _tabRescanDelay = 0.6f;
                    };
                }
            } else {
                var parts = AccessibleUiText.ReadParts(root).Distinct().ToArray();
                var labels = _items.Select(i => i.Label).ToHashSet(StringComparer.Ordinal);
                int insert = 0;
                foreach (var part in parts) {
                    if (string.IsNullOrWhiteSpace(part) || !labels.Add(part) || part == "關閉") continue;
                    _items.Insert(insert++, new DialogItem { Go = root, Type = ItemType.Information, Label = part });
                }
                bool hasIllustration = root.GetComponentsInChildren<Image>(false).Any(i => i.sprite != null
                    && i.rectTransform.rect.width > 100 && i.rectTransform.rect.height > 100);
                if (hasIllustration && parts.Length <= 2) {
                    // Only the visually verified overview page is described.
                    // Do not reuse this description for other help illustrations.
                    if (parts.Contains("玩法說明")) {
                        foreach (var key in new[] { "game_help_overview_intro", "game_help_overview_missions",
                            "game_help_overview_cards", "game_help_overview_worlds" })
                            _items.Insert(insert++, new DialogItem { Go = root, Type = ItemType.Information, Label = Loc.Get(key) });
                    } else _items.Insert(insert, new DialogItem { Go = root, Type = ItemType.Information,
                        Label = Loc.Get("game_help_image_note") });
                    foreach (var image in root.GetComponentsInChildren<Image>(false))
                        if (image.sprite != null && image.rectTransform.rect.width > 100 && image.rectTransform.rect.height > 100)
                            DebugLogger.Log(LogCategory.Handler, "GameHelpImage", $"page={string.Join("|", parts)} object={image.name} sprite={image.sprite.name} size={image.rectTransform.rect.size}");
                }
            }
            DebugLogger.Log(LogCategory.Handler, "GameHelp", $"index={IsGameHelpIndex(root)} items={_items.Count}");
        }
    }
}
