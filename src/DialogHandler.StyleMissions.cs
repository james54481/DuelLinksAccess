using System;
using System.Collections.Generic;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;
using UnityEngine;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private static string StyleMissionPath(Transform target)
        {
            var node = target?.GetComponent<HtjsonNode>();
            if (node?.replaceParam == null) return null;
            foreach (string key in new[] { "%sublooppath%", "%datapath%" })
                if (node.replaceParam.TryGetValue(key, out var value)
                    && StyleMissionPolicy.IsRowPath(value?.ToString())) return value.ToString();
            return null;
        }

        private static string StyleMissionRowPath(GameObject go, GameObject root)
        {
            // Only the native reward actuator at item/ButtonSet/Frame/Icon.
            var frame = go?.transform.parent;
            var buttons = frame?.parent;
            var row = buttons?.parent;
            if (go == null || go.name != "Icon" || frame?.name != "Frame"
                || buttons?.name != "ButtonSet" || row?.name != "item") return null;

            string path = StyleMissionPath(row.Find("TextArea"));
            for (var cur = go.transform; path == null && cur != null && cur != root.transform; cur = cur.parent)
                path = StyleMissionPath(cur);
            return path;
        }

        private static string StyleMissionRowLabel(string path)
        {
            string Read(string key) => LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(path + key, ""));
            return StyleMissionPolicy.Format(Read(".text"), Read(".value"));
        }

        private bool ApplyStyleMissionRows(GameObject root)
        {
            if (root == null || root.name != "HtjsonDialog") return false;
            var labeled = new HashSet<string>(StringComparer.Ordinal);
            var duplicates = new HashSet<DialogItem>();
            foreach (var item in _items)
            {
                if (item.Type != ItemType.Button) continue;
                string path = StyleMissionRowPath(item.Go, root);
                if (path == null) continue;
                string label = StyleMissionRowLabel(path);
                if (label == null) continue;
                if (!labeled.Add(path)) { duplicates.Add(item); continue; }
                item.Label = label;
                var icon = item.Go;
                item.LiveLabel = () =>
                {
                    string currentPath = StyleMissionRowPath(icon, root);
                    return (currentPath == null ? null : StyleMissionRowLabel(currentPath)) ?? label;
                };
            }
            if (labeled.Count == 0) return false;
            _items.RemoveAll(duplicates.Contains);
            MelonLoader.MelonLogger.Msg($"[StyleMissions] Labeled {labeled.Count} native mission reward rows");
            return true;
        }
    }
}
