using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;
using UnityEngine;

namespace DuelLinksAccess
{
    internal static class DuelRoomSearchData
    {
        internal static bool IsPage(GameObject root)
        {
            if (root == null || root.name != "HtjsonPage") return false;
            foreach (var node in root.GetComponentsInChildren<HtjsonNode>(false))
                if (node?.replaceParam != null)
                    foreach (string key in new[] { "%datapath%", "%sublooppath%", "%basepath%" })
                        if (node.replaceParam.TryGetValue(key, out var raw)
                            && DuelRoomSearchPolicy.SearchPage(raw?.ToString())) return true;
            return false;
        }
        internal static string Path(GameObject go, GameObject root, bool filter)
        {
            for (var t = go?.transform; t != null && t != root.transform; t = t.parent)
            {
                var data = t.GetComponent<HtjsonNode>()?.replaceParam;
                if (data == null) continue;
                foreach (string key in new[] { "%datapath%", "%sublooppath%", "%basepath%" })
                    if (data.TryGetValue(key, out var raw))
                    {
                        string path = filter ? DuelRoomSearchPolicy.Filter(raw?.ToString()) : DuelRoomSearchPolicy.Row(raw?.ToString());
                        if (path != null) return path;
                    }
            }
            return null;
        }
        internal static string Text(string path, string key) =>
            LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(path + "." + key, "")).Trim();
        internal static string Target(string path, bool info) => ClientWork.getStringByJsonPath(path + (info ? ".info" : ".link"), "");
        internal static string Summary(string path) => DuelRoomSearchPolicy.Summary(Text(path, "title"), Text(path, "entry"));
    }
}
