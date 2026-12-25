using System;
using MelonLoader;
using UnityEngine;
using Il2CppYgomSystem.UI;
using SettingsVC = Il2CppYgomGame.Settings.SettingsDialogViewController;

namespace DuelLinksAccess
{
    internal static class SettingsShortcut
    {
        private static bool _pending;
        private static float _requested;

        internal static void Request()
        {
            if (_pending) return;
            try
            {
                var managers = ViewControllerManager.namedManager;
                if (!GameStateTracker.IsGameReady || managers == null
                    || !managers.TryGetValue("dialog", out var dialogs))
                { ScreenReader.Say(Loc.Get("settings_shortcut_unavailable")); return; }
                var top = dialogs.GetStackTopViewController();
                if (top?.gameObject?.GetComponent<SettingsVC>() != null)
                { ScreenReader.Say(Loc.Get("settings_shortcut_already_open")); return; }
                // Keep outstanding confirmations and text entry intact. A tutorial
                // arrow is retained beneath the settings dialog, never dismissed.
                if (top != null && top.gameObject != null
                    && top.gameObject.name != "TutorialArrow" && top.gameObject.name != "TutorialArrowPart")
                { ScreenReader.Say(Loc.Get("settings_shortcut_close_dialog")); return; }
                // Use the game's menu scheme and native settings view, with its
                // own load/save/close handling. Do not write volume or tutorial state.
                bool accepted = Il2CppYgomSystem.Utility.UrlScheme.Open(
                    "menu://push.dialog/SettingsDialog?backenable=true", null, null, null);
                MelonLogger.Msg($"[SettingsShortcut] Ctrl+1 native request accepted={accepted}");
                if (!accepted)
                { ScreenReader.Say(Loc.Get("settings_shortcut_unavailable")); return; }
                _pending = true; _requested = Time.unscaledTime;
            }
            catch (Exception ex)
            {
                _pending = false;
                MelonLogger.Warning($"[SettingsShortcut] {ex.Message}");
                ScreenReader.Say(Loc.Get("settings_shortcut_unavailable"));
            }
        }

        internal static void Poll()
        {
            if (!_pending) return;
            try
            {
                var managers = ViewControllerManager.namedManager;
                if (managers != null && managers.TryGetValue("dialog", out var dialogs))
                {
                    var root = dialogs.GetStackTopViewController()?.gameObject;
                    if (root != null && root.GetComponent<SettingsVC>() != null)
                    {
                        _pending = false;
                        MelonLogger.Msg("[SettingsShortcut] Native SettingsDialog confirmed");
                        // Existing dialog scanning announces the controls and handles focus.
                        return;
                    }
                }
                if (Time.unscaledTime - _requested < 3f) return;
                _pending = false;
                MelonLogger.Warning("[SettingsShortcut] Native settings view not observed; no retry sent");
                ScreenReader.Say(Loc.Get("settings_shortcut_unavailable"));
            }
            catch { _pending = false; ScreenReader.Say(Loc.Get("settings_shortcut_unavailable")); }
        }
    }
}
