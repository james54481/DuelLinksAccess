using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.UI;
using Il2CppYgomSystem.Utility;
using UnityEngine;
using SelectWidget = Il2CppYgomGame.Htjson.SelectWidget;

namespace DuelLinksAccess
{
    // Observe the actual native opener. Never search all cached selectors for
    // an options array that happens to look like the currently open dropdown.
    internal static class DuelRoomPickerBindings
    {
        internal sealed class Snapshot
        {
            internal GameObject Owner;
            internal SelectWidget Source;
            internal string Field, Title;
            internal string[] Labels;
            internal float Opened;
            internal int RootId;
        }

        private static Snapshot _current;
        private static bool _registered;

        internal static string Field(GameObject control, GameObject owner)
        {
            for (var t = control.transform; t != null && t != owner.transform; t = t.parent)
            {
                var data = t.GetComponent<HtjsonNode>()?.replaceParam;
                if (data == null) continue;
                foreach (string key in new[] { "%datapath%", "%sublooppath%", "%basepath%" })
                    if (data.TryGetValue(key, out var raw))
                    {
                        string field = DuelRoomLabelPolicy.Field(raw?.ToString());
                        // Stop at the nearest field even if it is unsupported;
                        // walking past it can borrow an unrelated ancestor key.
                        if (field != null) return field;
                    }
            }
            return null;
        }

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            if (_registered) return;
            try
            {
                harmony.Patch(AccessTools.Method(typeof(SelectWidget), "OnSelectButton"),
                    prefix: new HarmonyMethod(typeof(DuelRoomPickerBindings).GetMethod(nameof(Capture), BindingFlags.NonPublic | BindingFlags.Static)));
                _registered = true;
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning($"[DuelRoomPicker] Opener observer unavailable: {ex.GetType().Name}");
            }
        }

        private static void Capture(SelectWidget __instance)
        {
            _current = null;
            try
            {
                var managers = ViewControllerManager.namedManager;
                if (managers == null || !managers.TryGetValue("content", out var content)) return;
                var owner = content.GetStackTopViewController()?.gameObject;
                if (owner == null || owner.name != "HtjsonPage" || __instance == null
                    || !__instance.gameObject.activeInHierarchy
                    || !__instance.transform.IsChildOf(owner.transform) || __instance.labels == null) return;
                var button = __instance.selectButton;
                string field = Field(button != null ? button.gameObject : __instance.gameObject, owner);
                if (!DuelRoomPickerPolicy.Supported(field)) return;
                // Freeze strings now: native widgets can share or mutate their
                // label arrays while constructing a later dropdown.
                string[] labels = __instance.labels.Select(x => LabelExtractor.StripRichText(x ?? "").Trim()).ToArray();
                if (!DuelRoomPickerPolicy.OptionsBelongToField(field, labels))
                {
                    DebugLogger.Log(LogCategory.Handler, "DuelRoomPicker", $"Rejected opener field={field} choices={labels.Length}");
                    return;
                }
                string title = LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(field + ".label", "")).Trim();
                if (title.Length == 0) return;
                _current = new Snapshot { Owner = owner, Source = __instance, Field = field,
                    Title = title, Labels = labels, Opened = Time.unscaledTime };
                DebugLogger.Log(LogCategory.Handler, "DuelRoomPicker", $"Captured opener field={field} choices={labels.Length}");
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "DuelRoomPicker", $"Opener: {ex.GetType().Name}");
            }
        }

        internal static Snapshot Read(GameObject root, GameObject owner, string[] rendered)
        {
            var snapshot = _current;
            if (snapshot == null || snapshot.Owner != owner || root == null || root.name != "PullDown"
                || !LabelExtractor.IsAlive(owner) || snapshot.Source == null
                || !snapshot.Source.gameObject.activeInHierarchy
                || !snapshot.Source.transform.IsChildOf(owner.transform)
                || !DuelRoomPickerPolicy.Matches(snapshot.Field, snapshot.Labels, rendered)) return null;
            if (snapshot.RootId == 0)
            {
                if (Time.unscaledTime - snapshot.Opened > 5f) return null;
                snapshot.RootId = root.GetInstanceID();
            }
            return root.GetInstanceID() == snapshot.RootId ? snapshot : null;
        }
    }
}
