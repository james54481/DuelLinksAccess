using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Menu;
using MelonLoader;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private void ApplyCharacterSeriesLabels(GameObject root)
        {
            if (root == null || root.name != "PullDown") return;
            try
            {
                var vc = root.GetComponent<PullDownViewController>();
                if (vc?.entrys == null) return;
                var entries = vc.entrys;
                var names = CharacterSeriesBindings.GetNames(root, entries.Length);
                if (names == null) return;
                // Validate every native destination before replacing the generic
                // scan, excluding the root click catcher and unused row clone.
                if (entries.Any(e => e == null || !e.activeInHierarchy)) return;
                var replacements = new System.Collections.Generic.List<DialogItem>();
                for (int i = 0; i < entries.Length; i++)
                {
                    var go = entries[i];
                    bool selected = go.GetComponentsInChildren<Image>(true).Any(image => image != null
                        && image.gameObject.activeInHierarchy && image.gameObject.name == "Check"
                        && image.sprite != null && image.sprite.name == "GUI_T_ComCheckmark2");
                    string label = selected ? Loc.Get("deck_auto_selected", names[i]) : names[i];
                    replacements.Add(new DialogItem { Go = go, Label = label, Type = ItemType.Button });
                    if (Main.DebugMode) MelonLogger.Msg($"[CharacterSeries] entry={i} name={names[i]} selected={selected}");
                }
                var cancel = root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b != null
                    && b.gameObject.activeInHierarchy && b.gameObject.name == "CancelButton");
                if (cancel != null) replacements.Add(new DialogItem { Go = cancel.gameObject,
                    Label = Loc.Get("screen_back"), Type = ItemType.Button });
                _items.Clear(); _items.AddRange(replacements);
            }
            catch (Exception ex) { MelonLogger.Warning($"[CharacterSeries] Keeping original scan: {ex.Message}"); }
        }
    }
}
