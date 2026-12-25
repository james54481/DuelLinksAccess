using System;
using System.Collections.Generic;
using Il2CppYgomSystem.UI;
using UnityEngine;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private static readonly HashSet<(string, string)> ObservedDominationSupports = new();
        private static (int Root, string Path, string Name, bool Known, float Started) _dominationCandidate;

        internal static bool KnownDominationSupport(string path, string name)
            => DominationDetailPolicy.SupportEntry(path, name)
                || ObservedDominationSupports.Contains((path, name));

        internal static void TrackDominationCharacter(GameObject root, string path, string name)
            => _dominationCandidate = (root.GetInstanceID(), path, name, KnownDominationSupport(path, name), Time.unscaledTime);

        internal static void CancelDominationSupport() => _dominationCandidate = default;

        private static void ConfirmDominationSupport(GameObject root)
        {
            var c = _dominationCandidate;
            if (root != null && !string.IsNullOrWhiteSpace(c.Name) &&
                DominationMapPolicy.DuelistPath(c.Path) != null &&
                DominationDetailPolicy.SupportObservation(c.Root, root.GetInstanceID(), Time.unscaledTime - c.Started))
            {
                ObservedDominationSupports.Add((c.Path, c.Name));
                DebugLogger.Log(LogCategory.Handler, "DominationSupport", $"Confirmed {c.Path}: {c.Name}");
            }
            CancelDominationSupport();
        }

        internal static bool OpeningDominationSupport(string dialogName)
        {
            if (dialogName != "HtjsonDialog") return false;
            try
            {
                var managers = ViewControllerManager.namedManager;
                if (managers == null || !managers.TryGetValue("content", out var content)) return false;
                var map = content?.GetStackTopViewController()?.gameObject;
                if (map == null || !DominationMapPolicy.Page(map.name)) return false;
                var c = _dominationCandidate;
                if (c.Known && DominationDetailPolicy.SupportObservation(c.Root, map.GetInstanceID(), Time.unscaledTime - c.Started))
                    return true;
                if (!managers.TryGetValue("dialog", out var dialogs)) return false;
                var root = dialogs?.GetStackTopViewController()?.gameObject;
                return ReadDominationSupport(root) != null;
            }
            catch { return false; }
        }

        private static string ReadDominationSupport(GameObject root)
            => root != null && root.name == "HtjsonDialog"
                ? DominationDetailPolicy.SupportBody(AccessibleUiText.ReadParts(root)) : null;
    }
}
