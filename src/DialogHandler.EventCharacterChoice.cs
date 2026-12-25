using System;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomSystem.Htjson;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private void ApplyEventCharacterChoices(GameObject root)
        {
            if (root == null || root.name != "HtjsonDialog") return;
            try
            {
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                {
                    if (button == null || !button.gameObject.activeInHierarchy || button.gameObject.name != "btn") continue;
                    var row = button.gameObject;
                    var data = row.GetComponent<HtjsonNode>()?.replaceParam;
                    if (data == null || !data.TryGetValue("%sublooppath%", out var binding)) continue;
                    string path = binding?.ToString();
                    if (!EventCharacterChoicePolicy.IsRow(path)) continue;

                    // Read this row's rendered text. Generic LabelExtractor's sibling
                    // search can cross into another row and swap the two identities.
                    var text = row.GetComponentsInChildren<Text>(true)
                        .Where(t => t != null && t.gameObject.activeInHierarchy)
                        .Select(t => LabelExtractor.StripRichText(t.text).Trim())
                        .Where(t => !string.IsNullOrWhiteSpace(t)).ToArray();
                    // Verified layout: character, deck, skill. Retain the original
                    // scan on unfamiliar layouts rather than guessing identities.
                    if (text.Length != 3) continue;
                    var previews = row.GetComponentsInChildren<Button>(true)
                        .Where(b => b != null && b != button && b.gameObject.activeInHierarchy).ToArray();
                    if (previews.Length != 1) continue;
                    string section = Il2CppYgomSystem.Utility.ClientWork.getStringByJsonPath(
                        EventCharacterChoicePolicy.SectionPath(path), "");
                    string label = Loc.Get("event_character_choice", text[0], text[1], text[2]);
                    if (!string.IsNullOrWhiteSpace(section)) label = LabelExtractor.StripRichText(section) + "，" + label;
                    int index = _items.FindIndex(item => item.Go != null
                        && (item.Go == row || item.Go.transform.IsChildOf(row.transform)));
                    if (index < 0) continue;
                    _items.RemoveAll(item => item.Go != null
                        && (item.Go == row || item.Go.transform.IsChildOf(row.transform)));
                    _items.Insert(index, new DialogItem { Go = row, Label = label, Type = ItemType.Button });
                    _items.Insert(index + 1, new DialogItem { Go = previews[0].gameObject,
                        Label = Loc.Get("event_character_preview", text[1]), Type = ItemType.Button });
                    if (Main.DebugMode) MelonLogger.Msg($"[EventCharacterChoice] row={path} select={label} preview={text[1]}");
                }
            }
            catch (Exception ex) { MelonLogger.Warning($"[EventCharacterChoice] {ex.Message}"); }
        }
    }
}
