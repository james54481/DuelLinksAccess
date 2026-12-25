using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    internal static class AccessibleTextEditor
    {
        private static Task<string> _pending;
        private static InputField _input;
        private static Func<bool> _isCurrent;
        private static Action _onApplied;
        private static Action<string> _onStandalone;
        private static readonly ConcurrentQueue<string> Events = new();
        private static volatile Process _process;
        private static bool _shown;
        private static volatile bool _timedOut;
        private static float _started, _releaseUntil;
        internal static bool BlocksGameInput => _pending != null || Time.unscaledTime < _releaseUntil;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(uint processId);

        internal static void Open(InputField input, bool playerName, Func<bool> isCurrent, Action onApplied = null)
            => Open(input, playerName ? TextEditPurpose.PlayerName : TextEditPurpose.FriendSearch, isCurrent, onApplied);

        internal static void Open(InputField input, TextEditPurpose purpose, Func<bool> isCurrent, Action onApplied = null)
        {
            if (input == null) return;
            Start(input, input.text, input.characterLimit, purpose, isCurrent, onApplied, null);
        }

        internal static void OpenShopSearch(string initial, Func<bool> isCurrent, Action<string> onApplied)
            => Start(null, initial, 100, TextEditPurpose.ShopSearch, isCurrent, null, onApplied);

        private static void Start(InputField input, string initial, int limit, TextEditPurpose purpose,
            Func<bool> isCurrent, Action onApplied, Action<string> onStandalone)
        {
            if (_pending != null) return;
            string title = Loc.Get(TextEditorPolicy.TitleKey(purpose));
            string field = Loc.Get(TextEditorPolicy.FieldKey(purpose));
            IntPtr owner = IntPtr.Zero;
            try {
                var candidate = FindWindow(null, "Yu-Gi-Oh! DUEL LINKS");
                GetWindowThreadProcessId(candidate, out uint pid);
                if (pid == Process.GetCurrentProcess().Id) owner = candidate;
            } catch { }
            string script = TextEditorWindowScript.Build(title, field, initial, Loc.Get("editor_apply"),
                Loc.Get("editor_cancel"), purpose == TextEditPurpose.PlayerName ? Loc.Get("editor_player_limits") : "",
                TextEditorPolicy.MinimumLength(purpose), TextEditorPolicy.MaximumLength(purpose, limit), owner.ToInt64());
            string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            _isCurrent = isCurrent; _onApplied = onApplied; _input = input; _onStandalone = onStandalone;
            _shown = false; _timedOut = false; _started = Time.unscaledTime;
            while (Events.TryDequeue(out _)) { }
            MelonLogger.Msg($"[TextEditor] Opening purpose={purpose} owned={owner != IntPtr.Zero}");
            ScreenReader.Say(Loc.Get("editor_opening"));
            _pending = Task.Run(() =>
            {
                if (_timedOut) return null;
                string executable = System.IO.Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                using var child = Process.Start(new ProcessStartInfo {
                    FileName = executable, Arguments = "-NoProfile -NonInteractive -STA -EncodedCommand " + encoded,
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                });
                if (child == null) throw new InvalidOperationException("Editor process did not start");
                _process = child;
                try {
                    if (_timedOut && !child.HasExited) child.Kill();
                    try { AllowSetForegroundWindow((uint)child.Id); } catch { }
                    var errors = child.StandardError.ReadToEndAsync();
                    string result = null;
                    string line;
                    while ((line = child.StandardOutput.ReadLine()) != null)
                    {
                        if (line == "STATE:SHOWN" || line == "STATE:FOCUSED" || line == "STATE:NOTFOCUSED"
                            || line == "STATE:CANCELLED") Events.Enqueue(line);
                        else if (TextEditorResult.TryRead(line, out string value)) result = value;
                    }
                    child.WaitForExit();
                    string stderr = errors.GetAwaiter().GetResult();
                    Events.Enqueue("EXIT:" + child.ExitCode + ":error=" + !string.IsNullOrWhiteSpace(stderr));
                    if (child.ExitCode != 0) throw new InvalidOperationException("Editor exited with code " + child.ExitCode);
                    return result;
                }
                finally { _process = null; }
            });
        }

        internal static void Poll()
        {
            while (Events.TryDequeue(out string state))
            {
                // Status only: never log names, search text or encoded input/results.
                MelonLogger.Msg("[TextEditor] " + state);
                if (state == "STATE:SHOWN") { _shown = true; ScreenReader.Say(Loc.Get("editor_opened")); }
                else if (state == "STATE:NOTFOCUSED") ScreenReader.Say(Loc.Get("editor_focus_missing"));
            }
            if (_pending == null) return;
            if (!_pending.IsCompleted)
            {
                if (!_shown && !_timedOut && Time.unscaledTime - _started > 15f)
                {
                    _timedOut = true;
                    try { var child = _process; if (child != null && !child.HasExited) child.Kill(); } catch { }
                    MelonLogger.Warning("[TextEditor] Startup timed out before SHOWN");
                    ScreenReader.Say(Loc.Get("editor_failed"));
                }
                return;
            }
            var completed = _pending; _pending = null;
            var input = _input; _input = null;
            var current = _isCurrent; _isCurrent = null;
            var applied = _onApplied; _onApplied = null;
            var standalone = _onStandalone; _onStandalone = null;
            _releaseUntil = Time.unscaledTime + 0.2f;
            if (completed.IsFaulted)
            {
                MelonLogger.Warning("[TextEditor] Failed: " + completed.Exception?.GetBaseException().GetType().Name);
                if (!_timedOut) ScreenReader.Say(Loc.Get("editor_failed"));
                return;
            }
            if (completed.Result == null)
            { if (!_timedOut) ScreenReader.Say(Loc.Get("editor_cancelled")); return; }
            try {
                if (standalone != null)
                {
                    if (current?.Invoke() == true) standalone(completed.Result);
                    else ScreenReader.Say(Loc.Get("editor_stale"));
                    return;
                }
                if (!TextEditorPolicy.CanApply(completed.Result, current?.Invoke() == true,
                    input != null && input.gameObject.activeInHierarchy))
                { MelonLogger.Msg("[TextEditor] Rejected stale target"); ScreenReader.Say(Loc.Get("editor_stale")); return; }
                input.text = completed.Result;
                applied?.Invoke();
                MelonLogger.Msg("[TextEditor] Applied to current input; no submission sent");
                ScreenReader.Say(Loc.Get("editor_applied"));
            }
            catch (Exception ex)
            { MelonLogger.Warning("[TextEditor] Apply failed: " + ex.GetType().Name); ScreenReader.Say(Loc.Get("editor_failed")); }
        }
    }
}
