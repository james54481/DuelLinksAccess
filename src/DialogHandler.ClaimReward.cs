using System.Linq;
using UnityEngine;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        private GameObject _compactClaimButton;
        private static GameObject _legacyMissionReceipt;
        private float _lastLegacyMissionClaim = -100f;

        internal static bool IsLegacyMissionReceiptElement(GameObject go)
            => _legacyMissionReceipt != null && go != null
                && (go == _legacyMissionReceipt || go.transform.IsChildOf(_legacyMissionReceipt.transform));

        private void TrackLegacyMissionClaim(DialogItem item)
        {
            if (_dialogRoot?.name != "Mission" || item?.Go == null
                || !item.Go.transform.IsChildOf(_dialogRoot.transform)) return;
            if ((item.Go.name == "btn" && item.Label == "全部接收")
                || (item.Go.name is "TextArea" or "ButtonSet" && item.Label.Contains("接收", System.StringComparison.Ordinal)))
                _lastLegacyMissionClaim = Time.unscaledTime;
        }

        private bool SetLegacyMissionReceipt(GameObject root, string text)
        {
            if (_legacyMissionReceipt == root && root != null) return true;
            _legacyMissionReceipt = null;
            bool recent = Time.unscaledTime - _lastLegacyMissionClaim < 12f;
            bool bulk = ClaimRewardPolicy.IsBulkResult(text);
            if (root.name != "HtjsonDialog" || !(recent || bulk)) return false;
            bool hasNative = root.GetComponentsInChildren<Il2CppYgomSystem.Htjson.HtjsonNode>(false)
                .Any(n => n != null && n.replaceParam != null
                    && ((n.replaceParam.TryGetValue("%datapath%", out var path) && EventGachaPolicy.IsReceiptRow(path?.ToString()))
                    || (n.replaceParam.TryGetValue("%sublooppath%", out var loop) && EventGachaPolicy.IsReceiptRow(loop?.ToString()))));
            if (!ClaimRewardPolicy.UseLegacyMissionReceipt(root.name, hasNative, IsEventGachaReceipt(root), recent, bulk))
                return false;
            _legacyMissionReceipt = root;
            _lastLegacyMissionClaim = -100f;
            DebugLogger.Log(LogCategory.Handler, "ClaimReward", "Using test305 native mission receipt reading.");
            return true;
        }

        private static Transform ClaimReceiptRow(GameObject go, GameObject root)
        {
            for (var t = go?.transform; t != null && t != root.transform; t = t.parent)
                if (t.name == "item") return t;
            return null;
        }

        private bool TryApplyBulkClaimReward(GameObject root, string dialogText)
        {
            if (root.name != "HtjsonDialog" || _items.Count < 2) return false;
            var controls = _items.Where(i => i.Go != null && i.Go.name == "Icon"
                && LabelExtractor.TryRewardItemIconText(i.Go) != null)
                .Select(i => (Entry: i, Row: ClaimReceiptRow(i.Go, root)))
                .Where(pair => pair.Row != null).ToArray();
            if (controls.Length == 0) return false;
            // Already received rewards, never the mission list or the native lottery.
            if (!ClaimRewardPolicy.IsBulkResult(dialogText)
                && !ClaimRewardPolicy.IsBulkResult(ReadDialogText(root))) return false;

            var confirms = _items.Where(i => i.Type == ItemType.Button && i.Go != null
                && i.Go.name == "btn" && ClaimRewardPolicy.IsConfirmation(i.Label)).ToArray();
            if (confirms.Length != 1) return false;
            var originals = _items.ToArray();
            var retained = new System.Collections.Generic.List<DialogItem>();
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (var item in originals)
            {
                var row = ClaimReceiptRow(item.Go, root);
                if (row == null)
                {
                    if (item != confirms[0]) retained.Add(item);
                    continue;
                }
                var matched = controls.FirstOrDefault(pair => pair.Row == row);
                // Preserve rows of other types (cards, skills) unless their
                // own formatter handles them. Never collapse by label only.
                if (matched.Entry == null) { retained.Add(item); continue; }
                if (!seen.Add(row.GetInstanceID())) continue;
                var native = matched.Entry;
                var reward = LabelExtractor.TryRewardItemIconText(native.Go, out int nativeId);
                var rendered = AccessibleUiText.ReadParts(row.gameObject);
                string named = ClaimRewardPolicy.BulkRowLabel(reward, rendered,
                    (label, number) => Loc.Get("claim_reward_printed_number", label, number));
                string profileKey = ClaimRewardPolicy.ProfileIconKey(nativeId, reward);
                native.Label = profileKey == null ? named
                    : ClaimRewardPolicy.KnownProfileIconLabel(Loc.Get(profileKey), named);
                native.LiveLabel = null;
                native.SettingsTarget ??= row.gameObject;
                retained.Add(native);
            }
            if (seen.Count == 0) return false;
            retained.Add(confirms[0]);
            _items.Clear();
            _items.AddRange(retained);
            _dialogRoot = root;
            _focusIndex = 0;
            _textMode = false;
            _lastDialogText = dialogText;
            string warning = ClaimRewardPolicy.ClaimWarning(ReadDialogText(root));
            if (!string.IsNullOrWhiteSpace(warning)) ScreenReader.Say(warning);
            AnnounceCurrentItem(queued: warning != null);
            DebugLogger.Log(LogCategory.Handler, "ClaimReward", $"Bulk receipt: {seen.Count} native item rows, {_items.Count} keyboard entries.");
            return true;
        }

        private bool TryCompactClaimReward(GameObject root)
        {
            // Work with the final accessibility list, including any extra
            // paragraph emitted by the information reader. Trust the same
            // native item binding that already names the real reward icon.
            if (root.name != "HtjsonDialog" || _items.Count < 2) return false;
            var confirms = _items.Where(i => i.Type == ItemType.Button && i.Go != null
                && i.Go.name == "btn" && ClaimRewardPolicy.IsConfirmation(i.Label)).ToArray();
            if (confirms.Length != 1) return false;

            var rewards = _items.Where(i => i.Go != null && i.Go.name == "Icon")
                .Select(i => (Item: i, Reward: LabelExtractor.TryRewardItemIconText(i.Go)))
                .Where(pair => pair.Reward != null).ToArray();
            if (rewards.Length != 1) return false;
            var icon = rewards[0].Item;
            var reward = LabelExtractor.TryRewardItemIconText(icon.Go, out int nativeId);
            var confirm = confirms[0];
            string profileKey = ClaimRewardPolicy.ProfileIconKey(nativeId, reward);
            var iconRow = ClaimReceiptRow(icon.Go, root);
            var extraEntries = _items.Where(i => i != icon && i != confirm)
                .Where(i => profileKey == null || iconRow == null || ClaimReceiptRow(i.Go, root) != iconRow
                    || !ClaimRewardPolicy.IsGenericProfileIcon(i.Label))
                .Select(i => (i.Label, i.Type == ItemType.Information || i.Type == ItemType.Header));
            if (!ClaimRewardPolicy.TryReadExtras(reward, extraEntries, out string printedNumber))
                return false;

            var rewardRect = icon.Go.transform.TryCast<RectTransform>();
            if (profileKey != null) reward = ClaimRewardPolicy.KnownProfileIconLabel(Loc.Get(profileKey), reward);
            string description = printedNumber == null ? reward
                : Loc.Get("claim_reward_printed_number", reward, printedNumber);
            string warning = ClaimRewardPolicy.ClaimWarning(ReadDialogText(root));
            if (warning != null) description += " " + warning;
            string line = Loc.Get("claim_reward_confirm_line", description);
            _items.Clear();
            _focusIndex = 0;
            _compactClaimButton = confirm.Go;
            _dialogRoot = root;
            _textMode = false;
            confirm.Label = line;
            confirm.LiveLabel = () => line;
            if (rewardRect != null)
                confirm.ReadDetails = () =>
                {
                    if (GetTopVcRoot(_activeManager) == root && !ClickDialogTab(rewardRect))
                        ScreenReader.Say(Loc.Get("dialog_click_error"));
                };
            _items.Add(confirm);
            _lastDialogText = line;
            DebugLogger.Log(LogCategory.Handler, "ClaimReward", $"Merged final list into one native receipt: {reward}");
            AnnounceCurrentItem();
            return true;
        }
    }
}
