using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppYgomGame.Menu;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;
using UnityEngine;
using UnityEngine.UI;
using SelectWidget = Il2CppYgomGame.Htjson.SelectWidget;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private sealed class RoomPicker
        {
            internal GameObject Root, Owner;
            internal SelectWidget Source;
            internal GameObject[] Entries;
            internal string[] Labels;
            internal string Field, Title;
        }

        private RoomPicker ReadRoomPicker(GameObject root)
        {
            if (root == null || root.name != "PullDown" || GetTopVcRoot("dialog") != root) return null;
            try
            {
                var owner = GetTopVcRoot("content");
                if (owner == null || owner.name != "HtjsonPage") return null;
                var vc = root.GetComponent<PullDownViewController>();
                if (vc?.entrys == null || vc.entrys.Length == 0) return null;
                // entrys is the native ordered destination list. Do not include
                // the empty clone or the surrounding click-to-dismiss surface.
                var entries = vc.entrys.ToArray();
                if (entries.Any(e => e == null || !e.activeInHierarchy || !e.transform.IsChildOf(root.transform))) return null;
                var labels = entries.Select(e => string.Join(" ", e.GetComponentsInChildren<Text>(true)
                    .Where(t => t != null && t.gameObject.activeInHierarchy)
                    .Select(t => LabelExtractor.StripRichText(t.text ?? "").Trim())
                    .Where(t => t.Length > 0).Distinct())).ToArray();
                var source = DuelRoomPickerBindings.Read(root, owner, labels);
                if (source == null) return null;
                return new RoomPicker { Root = root, Owner = owner, Source = source.Source,
                    Entries = entries, Labels = labels, Field = source.Field, Title = source.Title };
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "DuelRoomPicker", $"Read: {ex.GetType().Name}");
                return null;
            }
        }

        private static bool RoomEntrySelected(GameObject entry) => entry != null
            && entry.GetComponentsInChildren<Image>(true).Any(image => image != null
                && image.gameObject.activeInHierarchy && image.gameObject.name == "Check"
                && image.sprite != null && image.sprite.name == "GUI_T_ComCheckmark2");

        private void ApplyRoomPicker(RoomPicker picker)
        {
            if (picker == null || GetTopVcRoot("dialog") != picker.Root
                || GetTopVcRoot("content") != picker.Owner) return;
            var keep = new List<DialogItem>();
            foreach (int i in Enumerable.Range(0, picker.Entries.Length))
            {
                var entry = picker.Entries[i];
                string label = picker.Labels[i];
                keep.Add(new DialogItem { Go = entry, Type = ItemType.Button,
                    Label = DuelRoomPickerPolicy.Label(label, RoomEntrySelected(entry)),
                    LiveLabel = () => DuelRoomPickerPolicy.Label(label, RoomEntrySelected(entry)) });
            }
            var cancel = picker.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(button => button != null
                && button.gameObject.activeInHierarchy && button.gameObject.name == "CancelButton");
            if (cancel == null) return; // Keep the generic scan if no native way back is bound.
            keep.Add(new DialogItem { Go = cancel.gameObject, Type = ItemType.Button, Label = Loc.Get("screen_back") });
            _items.Clear();
            _items.AddRange(keep);
            DebugLogger.Log(LogCategory.Handler, "DuelRoomPicker", $"field={picker.Field} nativeChoices={picker.Entries.Length}");
        }
    }
}
