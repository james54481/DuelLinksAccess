using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppYgomGame.Customize;
using Il2CppYgomSystem.UI;
using MelonLoader;

namespace DuelLinksAccess
{
    internal static class DeckAccessoryRows
    {
        private sealed class Row
        {
            internal AccessoriesListRow Native;
            internal string[] Ids;
            internal int[] Buttons;
        }
        private static readonly Dictionary<int, Row> Rows = new();
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            var target = AccessTools.Method(typeof(AccessoriesListRow), nameof(AccessoriesListRow.SetListener));
            if (target == null) { MelonLogger.Warning("[DeckAccessories] native row binding unavailable"); return; }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(DeckAccessoryRows), nameof(Capture)));
        }

        private static void Capture(AccessoriesListRow __instance, Il2CppSystem.Collections.Generic.List<string> __0)
        {
            try
            {
                if (__instance == null) return;
                int key = __instance.GetInstanceID();
                Rows.Remove(key);
                var buttons = __instance.buttons;
                if (__0 == null || buttons == null) return;
                if (Rows.Count >= 512)
                {
                    var dead = new List<int>();
                    foreach (var pair in Rows) if (pair.Value.Native == null) dead.Add(pair.Key);
                    foreach (int id in dead) Rows.Remove(id);
                    if (Rows.Count >= 512) Rows.Clear();
                }
                int count = Math.Min(__0.Count, buttons.Count);
                var row = new Row { Native = __instance, Ids = new string[count], Buttons = new int[count] };
                for (int i = 0; i < count; i++)
                {
                    row.Ids[i] = __0[i];
                    row.Buttons[i] = buttons[i] != null ? buttons[i].GetInstanceID() : -1;
                }
                Rows[key] = row;
            }
            catch (Exception e) { DebugLogger.Log(LogCategory.Handler, "DeckAccessories", e.Message); }
        }

        internal static Dictionary<string, YgomButton> Read(AccessoriesListDialogViewController vc)
        {
            var cells = new Dictionary<string, YgomButton>(StringComparer.Ordinal);
            var content = vc?.scrollRect?.content;
            if (content == null) return cells;
            for (int index = 0; index < content.childCount; index++)
            {
                var row = content.GetChild(index)?.GetComponent<AccessoriesListRow>();
                if (row == null || !row.gameObject.activeInHierarchy
                    || !Rows.TryGetValue(row.GetInstanceID(), out var binding) || binding.Native != row) continue;
                var buttons = row.buttons;
                if (buttons == null) continue;
                for (int i = 0; i < binding.Ids.Length && i < buttons.Count; i++)
                {
                    string id = binding.Ids[i];
                    var button = buttons[i];
                    if (!DeckAccessoryPolicy.TryId(id, out _) || button == null || !button.gameObject.activeInHierarchy
                        || button.GetInstanceID() != binding.Buttons[i] || !button.IsInteractable()) continue;
                    cells.TryAdd(id, button);
                }
            }
            return cells;
        }
    }
}
