using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.UI;

namespace DuelLinksAccess
{
    // The activity animation is not a dialog VC. Gate native confirmation on
    // the observed result-to-map sequence and the active input-cover owner.
    internal static class DominationResultOverlay
    {
        private static float _resultAt = -100f, _captureAt = -100f, _clickAt;
        private static float _enteredMapAt = -100f, _nextRewardScan;
        private static bool _mapFlow, _spokenCapture, _spokenReward, _rewardFlow;
        private static int _mapId, _announcementId;
        private static GameObject _next;
        internal static bool Update()
        {
            try { return UpdateCore(); }
            catch (Exception e)
            {
                DebugLogger.Log(LogCategory.Handler, "DominationResult", e.GetType().Name);
                Reset();
                return false;
            }
        }
        private static void Reset()
        {
            _mapId = _announcementId = 0;
            _mapFlow = _rewardFlow = _spokenCapture = _spokenReward = false;
            _resultAt = _captureAt = _enteredMapAt = -100f;
            _next = null;
            _nextRewardScan = 0f;
        }
        private static bool UpdateCore()
        {
            var managers = ViewControllerManager.namedManager;
            if (managers == null || !managers.TryGetValue("content", out var content))
                return false;
            var page = content?.GetStackTopViewController()?.gameObject;
            if (!LabelExtractor.IsAlive(page) || !page.activeInHierarchy) return false;
            var now = Time.unscaledTime;
            if (DominationResultPolicy.Result(page.name))
            {
                Reset();
                _resultAt = now;
                return false;
            }

            bool dialogOpen = GameStateTracker.CurrentScreen == GameScreen.Dialog
                || (managers.TryGetValue("dialog", out var dialog) && dialog?.GetStackTopViewController() != null);
            if (dialogOpen) return false;

            if (DominationResultPolicy.Map(page.name))
            {
                if (_mapId != page.GetInstanceID())
                {
                    _mapId = page.GetInstanceID();
                    _mapFlow = DominationResultPolicy.AfterResult(page.name, now - _resultAt);
                    _enteredMapAt = now;
                    _spokenCapture = false;
                    _announcementId = 0;
                }
                if (!_mapFlow) return false;
                var cover = ScreenCoverViewController.Instance;
                var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
                bool active = CoverReady(cover);
                if (!DominationResultPolicy.Capturable(_mapFlow, dialogOpen, active,
                        active && Owns(TopHit(center), cover.gameObject)))
                {
                    // The cover can appear a few frames after the result leaves.
                    if (!_spokenCapture && now - _enteredMapAt <= 1.1f) return true;
                    if (_spokenCapture && now - _captureAt <= 0.65f) return true;
                    _mapFlow = false;
                    return false;
                }
                var owner = cover.m_currentInfo.go;
                int id = owner.GetInstanceID();
                _captureAt = now;
                if (!_spokenCapture || _announcementId != id)
                {
                    _announcementId = id;
                    _spokenCapture = true;
                    ScreenReader.Say(Loc.Get("domination_capture_continue"));
                    DebugLogger.Log(LogCategory.Handler, "DominationResult", "Activity capture prompt owns input.");
                }
                if (Confirm() && now >= _clickAt)
                {
                    _clickAt = now + 0.55f;
                    // OnClick is the game's own handler for this cover. Never
                    // invoke the stored callback directly or click through it.
                    if (CoverReady(cover) && cover.m_currentInfo.go == owner && Owns(TopHit(center), cover.gameObject))
                        cover.OnClick();
                }
                else if (InputManager.TryConsumeKeyDown(KeyCode.Tab))
                    ScreenReader.Say(Loc.Get("domination_capture_continue"));
                return true;
            }

            if (!_rewardFlow && DominationResultPolicy.AfterCapture(page.name, now - _captureAt))
            { _rewardFlow = true; _nextRewardScan = 0f; }
            if (!_rewardFlow || !DominationResultPolicy.Reward(page.name))
            {
                // Do not carry the event context into unrelated shops or rewards.
                if (!DominationResultPolicy.Reward(page.name))
                {
                    _rewardFlow = _spokenReward = false;
                    _next = null;
                    if (now - _captureAt > 6f) _mapFlow = false;
                }
                return false;
            }

            if (!LabelExtractor.IsAlive(_next) || !_next.activeInHierarchy || !Owns(_next, page))
            {
                if (now < _nextRewardScan) return false;
                _nextRewardScan = now + 0.2f;
                _next = FindNext(page);
            }
            if (!LabelExtractor.IsAlive(_next)) return false;
            if (!_spokenReward)
            {
                _spokenReward = true;
                ScreenReader.Say(Loc.Get("domination_reward_continue"));
                DebugLogger.Log(LogCategory.Handler, "DominationResult", "Activity reward next caption is active.");
            }
            if (Confirm() && now >= _clickAt)
            {
                _clickAt = now + 0.55f;
                // The reward button is graphical, not a generic selectable.
                // Use its native label's position, never the obscured map.
                if (Main.TryGetUiScreenPos(_next, out var point))
                {
                    var hit = TopHit(point);
                    var cover = ScreenCoverViewController.Instance;
                    if (Owns(hit, page) || (CoverReady(cover) && Owns(hit, cover.gameObject)))
                        Main.ClickViaHardwareMouse(point, "DominationReward-next", requireForeground: true);
                }
            }
            else if (InputManager.TryConsumeKeyDown(KeyCode.Tab))
                ScreenReader.Say(Loc.Get("domination_reward_continue"));
            return true;
        }

        private static bool Confirm() => InputManager.TryConsumeKeyDown(KeyCode.Return)
            || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter)
            || InputManager.TryConsumeKeyDown(KeyCode.Space);

        private static GameObject FindNext(GameObject page)
        {
            var labels = page.GetComponentsInChildren<Text>(false)
                .Where(t => t != null && t.isActiveAndEnabled && IsNext(t.text)).Select(t => t.gameObject)
                .Concat(page.GetComponentsInChildren<YgomTextAccessor>(false)
                    .Where(t => t != null && t.isActiveAndEnabled && IsNext(t.text)).Select(t => t.gameObject))
                .GroupBy(t => t.GetInstanceID()).Take(2).ToArray();
            return labels.Length == 1 ? labels[0].First() : null;
        }
        private static bool IsNext(string text)
            => DominationResultPolicy.IsNext(LabelExtractor.StripRichText(text ?? "").Trim());
        private static bool CoverReady(ScreenCoverViewController cover) =>
            cover != null && cover.gameObject.activeInHierarchy && cover.IsActive()
            && cover.m_currentInfo != null && LabelExtractor.IsAlive(cover.m_currentInfo.go)
            && cover.m_currentInfo.action != null;
        private static bool Owns(GameObject target, GameObject root)
            => target != null && root != null && (target == root || target.transform.IsChildOf(root.transform));
        private static GameObject TopHit(Vector2 point)
        {
            if (EventSystem.current == null) return null;
            var pointer = new PointerEventData(EventSystem.current) { position = point };
            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            return hits.Count == 0 ? null : hits[0].gameObject;
        }
    }
}
