using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using MelonLoader;
namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private void ApplyStoreGiftDialog(GameObject root, StoreGiftKind kind, string original)
        {
            if (kind == StoreGiftKind.None || root == null || GetTopVcRoot("content")?.name != "Store") return;
            try
            {
                var close = _items.Where(i => i.Go != null && i.Type == ItemType.Button
                    && i.Go.name == "btn" && (i.Label == "關閉" || i.Label == "Close")).ToArray();
                if (close.Length != 1) { AnnounceDialogText(original); return; }
                var nodes = root.GetComponentsInChildren<Transform>(false);
                var entries = new List<(GameObject Go, string Value, Transform Row)>();
                var seen = new HashSet<GameObject>();
                string title = StoreGiftPolicy.Title(kind);
                foreach (var t in nodes)
                {
                    if (t == null || !seen.Add(t.gameObject) || !t.gameObject.activeInHierarchy) continue;
                    // Preserve visible native text in hierarchy order, even if
                    // the same item or quantity occurs in another offer.
                    bool withinBody = false;
                    Transform row = null;
                    for (var parent = t.parent; parent != null && parent != root.transform; parent = parent.parent)
                    {
                        if (row == null && parent.name == "hl") row = parent;
                        if (parent.name == "ScrollContent"
                            || ((kind == StoreGiftKind.ImportantMatters || StoreGiftPolicy.IsLegalDocument(kind)) && parent.name == "body"))
                        { withinBody = true; break; }
                    }
                    if (!withinBody || t.gameObject.GetComponentInParent<Scrollbar>() != null
                        || t == close[0].Go.transform || t.IsChildOf(close[0].Go.transform)) continue;
                    var accessor = t.GetComponent<Il2CppYgomSystem.UI.YgomTextAccessor>();
                    var uiText = t.GetComponent<Text>();
                    string value = LabelExtractor.StripRichText(accessor?.text ?? uiText?.text ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(value) || LabelExtractor.IsPlaceholderText(value)
                        || value == title || value == "關閉" || value == "Close") continue;
                    entries.Add((t.gameObject, value, row));
                }
                if (entries.Count == 0) { AnnounceDialogText(original); return; }

                var rows = new List<DialogItem>();
                var consumed = new HashSet<GameObject>();
                foreach (var entry in entries)
                {
                    if (consumed.Contains(entry.Go)) continue;
                    if (kind == StoreGiftKind.Contents && entry.Row != null)
                    {
                        var peers = entries.Where(x => x.Row == entry.Row).ToArray();
                        if (StoreGiftPolicy.TryQuantityRow(peers.Select(x => x.Value), out var name, out var quantity))
                        {
                            var named = peers.First(x => x.Value == name);
                            rows.Add(new DialogItem { Go = named.Go, SettingsTarget = named.Go,
                                Label = Loc.Get("store_gift_quantity", name, quantity), Type = ItemType.Information });
                            foreach (var peer in peers) consumed.Add(peer.Go);
                            continue;
                        }
                    }
                    foreach (string paragraph in (StoreGiftPolicy.IsLegalDocument(kind) ? StoreGiftPolicy.LegalLines(entry.Value) : EventDetailText.Paragraphs(entry.Value)))
                        rows.Add(new DialogItem { Go = entry.Go, SettingsTarget = entry.Go,
                            Label = paragraph, Type = ItemType.Information });
                    consumed.Add(entry.Go);
                }
                if (rows.Count < 2) { AnnounceDialogText(original); return; }
                // Exactly these two read-only Store dialogs; do not change
                // other Htjson dialogs, payment buttons, or native close.
                _items.Clear();
                _items.AddRange(rows);
                _items.Add(close[0]);
                MelonLogger.Msg("[StoreGift] " + kind + " reading items=" + rows.Count);
                if (!StoreGiftPolicy.IsLegalDocument(kind)) foreach (var item in rows)
                    MelonLogger.Msg("[StoreGift] " + item.Label + " path=" + GetGameObjectPath(item.Go));
            }
            catch (Exception ex)
            {
                MelonLogger.Msg("[StoreGift] scan failed: " + ex.GetType().Name);
                AnnounceDialogText(original);
            }
        }
    }
}