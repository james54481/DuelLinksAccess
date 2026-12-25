using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Htjson;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private bool IsShopIntroduction(GameObject root)
        {
            if (root == null || root.name != "HtjsonDialog"
                || GetTopVcRoot("content")?.name != "ShopLineup") return false;
            return root.GetComponentsInChildren<Button>(true).Any(b => b != null
                && b.gameObject.activeInHierarchy && b.gameObject.name == "box_btn_close")
                && root.GetComponentsInChildren<Transform>(true).Any(t => t != null
                    && t.gameObject.activeInHierarchy && t.name == "shop_link");
        }

        private void ApplyShopIntroduction(GameObject root)
        {
            if (!IsShopIntroduction(root)) return;
            // Headings and paragraphs become explicit reading destinations.
            // Keep the actual native shop / card-list / close buttons untouched.
            _items.RemoveAll(i => i.Type == ItemType.Header);
            var transforms = root.GetComponentsInChildren<Transform>(true);
            var order = new Dictionary<GameObject, int>();
            for (int i = 0; i < transforms.Length; i++) order[transforms[i].gameObject] = i;
            int cardPosition = 0, unnamedCards = 0, skippedArt = 0;
            foreach (var card in root.GetComponentsInChildren<CardWidget>(true))
            {
                if (card == null || !card.gameObject.activeInHierarchy) continue;
                var captured = card;
                var go = card.gameObject;
                _items.RemoveAll(i => i.Go == go || (i.Go != null && i.Go.transform.IsChildOf(go.transform)));
                // The intro uses CardWidget on both cards and chapter/box art.
                // The native interactive card buttons are separate from art;
                // retain them even if the localized name is not yet available.
                if (!HasShopIntroCardControl(captured))
                {
                    skippedArt++;
                    continue;
                }
                int position = ++cardPosition;
                string firstName = ShopCardName(captured);
                if (string.IsNullOrWhiteSpace(firstName)) unnamedCards++;
                Func<string> label = () =>
                {
                    string name = ShopCardName(captured);
                    return string.IsNullOrWhiteSpace(name) ? Loc.Get("shop_intro_card_position", position)
                        : Loc.Get("shop_lineup_card", name);
                };
                _items.Add(new DialogItem { Go = go, SettingsTarget = go, Type = ItemType.Button,
                    Label = label(), LiveLabel = label,
                    NativeAction = () => {
                        if (GetTopVcRoot("dialog") != root || !LabelExtractor.IsAlive(go)
                            || !go.activeInHierarchy || !HasShopIntroCardControl(captured)) return;
                        if (!captured.loaded) { ScreenReader.Say(Loc.Get("shop_item_loading")); return; }
                        captured.OnButton();
                    } });
            }
            var spoken = new HashSet<string>(_items.Select(i => i.Label), StringComparer.Ordinal);
            foreach (var text in root.GetComponentsInChildren<Text>(true))
            {
                if (text == null || !text.gameObject.activeInHierarchy) continue;
                var go = text.gameObject;
                if (go.GetComponentInParent<Scrollbar>() != null) continue;
                // Native button text is already a destination; do not repeat it.
                if (_items.Any(i => i.Type == ItemType.Button && i.Go != null
                    && (i.Go == go || go.transform.IsChildOf(i.Go.transform)))) continue;
                if (go.GetComponentInParent<CardWidget>() != null) continue;
                foreach (string line in EventDetailText.Paragraphs(LabelExtractor.StripRichText(text.text)))
                    if (!LabelExtractor.IsPlaceholderText(line) && spoken.Add(line))
                        _items.Add(new DialogItem { Go = go, SettingsTarget = go,
                            Type = ItemType.Information, Label = line });
            }
            // Stable DOM order preserves multiple lines from one native text field.
            var sorted = _items.Select((item, index) => new { item, index })
                .OrderBy(x => x.item.Go != null && order.TryGetValue(x.item.Go, out int n) ? n : int.MaxValue)
                .ThenBy(x => x.index).Select(x => x.item).ToArray();
            _items.Clear(); _items.AddRange(sorted);
            MelonLoader.MelonLogger.Msg($"[ShopIntroduction] reading items={_items.Count}; cardControls={cardPosition}; unnamed={unnamedCards}; skippedArt={skippedArt}");
        }

        private static bool HasShopIntroCardControl(CardWidget card)
        {
            try
            {
                return card != null && card.gameObject.activeInHierarchy
                    && card.gameObject.GetComponentsInChildren<Button>(false).Any(button =>
                        button != null && button.isActiveAndEnabled && button.IsInteractable());
            }
            catch { return false; }
        }

        private static string ShopCardName(CardWidget card)
        {
            try
            {
                // Native identity can be available before the image completes.
                var iid = card?.iid;
                if (ReferenceEquals(iid, null) || iid.GetCategory().ToString() != "CARD") return null;
                int id = iid.GetMrk();
                if (id <= 0) return null;
                string name = CardFormatter.GetName(id);
                return string.Equals(name, Loc.Get("duel_unknown_card"), StringComparison.Ordinal) ? null : name;
            }
            catch { return null; }
        }
    }
}
