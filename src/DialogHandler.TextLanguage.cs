using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Menu;
using DownloadVC = Il2CppYgomGame.Settings.DownloadSettingsDialogViewController;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private void TidyTextLanguagePicker(GameObject root)
        {
            if (root == null || root.name != "PullDown") return;
            try
            {
                var managers = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (managers == null || !managers.TryGetValue("dialog", out var manager)) return;
                bool downloadOwner = false;
                for (int i = 0; i < manager.GetStackCount(); i++)
                    if (manager.GetStackViewController(i)?.gameObject?.GetComponent<DownloadVC>() != null)
                        downloadOwner = true;
                if (!downloadOwner) return;
                var vc = root.GetComponent<PullDownViewController>();
                if (vc?.entrys == null) return;
                var entries = vc.entrys;
                // Only the two observed download-language layouts.
                if ((entries.Length != 9 && entries.Length != 4)
                    || entries.Any(e => e == null || !e.activeInHierarchy)) return;
                var labels = entries.Select(e => string.Join(" ", e.GetComponentsInChildren<Text>(true)
                    .Where(t => t != null && t.gameObject.activeInHierarchy)
                    .Select(t => LabelExtractor.StripRichText(t.text).Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t)))).ToArray();
                if (labels.Distinct().Count() != entries.Length || labels.Any(string.IsNullOrWhiteSpace)) return;
                bool textLanguages = entries.Length == 9 && labels.Contains("English")
                    && labels.Contains("한국어") && labels.Contains("中文(繁體)");
                bool voiceLanguages = entries.Length == 4 && labels.Contains("----")
                    && labels.Contains("日本語") && labels.Contains("English") && labels.Contains("한국어");
                if (!textLanguages && !voiceLanguages) return;
                var keep = new System.Collections.Generic.List<DialogItem>();
                for (int i = 0; i < entries.Length; i++)
                {
                    var go = entries[i];
                    bool selected = go.GetComponentsInChildren<Image>(true).Any(image => image != null
                        && image.gameObject.activeInHierarchy && image.gameObject.name == "Check"
                        && image.sprite != null && image.sprite.name == "GUI_T_ComCheckmark2");
                    string label = voiceLanguages && labels[i] == "----"
                        ? Loc.Get("download_voice_unnamed") : labels[i];
                    keep.Add(new DialogItem { Go = go, Type = ItemType.Button,
                        Label = selected ? Loc.Get("deck_auto_selected", label) : label });
                }
                var cancel = root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b != null
                    && b.gameObject.activeInHierarchy && b.gameObject.name == "CancelButton");
                if (cancel != null) keep.Add(new DialogItem { Go = cancel.gameObject,
                    Label = Loc.Get("screen_back"), Type = ItemType.Button });
                _items.Clear(); _items.AddRange(keep);
                MelonLoader.MelonLogger.Msg($"[DownloadLanguagePicker] native choices={entries.Length} total={keep.Count}");
            }
            catch (Exception ex) { MelonLoader.MelonLogger.Warning($"[TextLanguagePicker] Keeping original scan: {ex.Message}"); }
        }
    }
}
