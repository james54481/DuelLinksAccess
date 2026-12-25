using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppYgomGame.Menu;
using Il2CppYgomGame.Utility;

namespace DuelLinksAccess
{
    // Observe the exact series order passed to the native selector. Never
    // infer a series from entry number or from a list of unlocked worlds.
    internal static class CharacterSeriesBindings
    {
        private static bool _registered;
        private static CharaFilterDialogViewController _owner;
        private static string[] _names;
        private static float _opened;
        private static int _rootId;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            if (_registered) return;
            try
            {
                harmony.Patch(AccessTools.Method(typeof(CharaFilterDialogViewController), "OpenCharaFilterPullDown"),
                    prefix: new HarmonyMethod(typeof(CharacterSeriesBindings).GetMethod(nameof(Capture), BindingFlags.NonPublic | BindingFlags.Static)));
                _registered = true;
            }
            catch (Exception ex) { MelonLogger.Warning($"[CharacterSeries] Observer unavailable: {ex.Message}"); }
        }

        private static void Capture(Il2CppSystem.Collections.Generic.List<CharaUtil.SeriesID> __0)
        {
            _owner = null; _names = null; _rootId = 0;
            try
            {
                var managers = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
                if (managers == null || !managers.TryGetValue("dialog", out var manager)) return;
                var owner = manager.GetStackTopViewController()?.gameObject?.GetComponent<CharaFilterDialogViewController>();
                if (owner == null || __0 == null) return;
                var names = new List<string> { CharaFilterDialogViewController.textAllSeries };
                for (int i = 0; i < __0.Count; i++)
                {
                    if (__0[i] == CharaUtil.SeriesID.NONE) continue;
                    string name = SeriesIDExtend.GetDisplayName(__0[i]);
                    if (string.IsNullOrWhiteSpace(name)) return;
                    names.Add(name);
                }
                if (string.IsNullOrWhiteSpace(names[0])) return;
                _owner = owner; _names = names.ToArray(); _opened = Time.unscaledTime;
                if (Main.DebugMode) MelonLogger.Msg($"[CharacterSeries] Captured native order: {string.Join(",", _names)}");
            }
            catch (Exception ex) { MelonLogger.Warning($"[CharacterSeries] Capture: {ex.Message}"); }
        }

        internal static string[] GetNames(GameObject root, int count)
        {
            if (_owner == null || !LabelExtractor.IsAlive(_owner.gameObject) || _names == null
                || root == null || _names.Length != count) return null;
            var managers = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
            if (managers == null || !managers.TryGetValue("dialog", out var manager)
                || manager.GetStackCount() < 2) return null;
            bool ownerPresent = false;
            for (int i = 0; i < manager.GetStackCount(); i++)
                if (manager.GetStackViewController(i)?.gameObject == _owner.gameObject) ownerPresent = true;
            if (!ownerPresent) return null;
            if (_rootId == 0)
            {
                if (Time.unscaledTime - _opened > 5f) return null;
                _rootId = root.GetInstanceID();
            }
            return root.GetInstanceID() == _rootId ? _names : null;
        }
    }
}
