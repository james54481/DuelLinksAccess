using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomGame.Htjson;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private GameObject _dominationRoot;
        private string _dominationSignature, _dominationPending, _dominationRestoreKey;
        private string _dominationSelectedArea;
        private bool _dominationFollowDuelists;
        private float _dominationPollAt, _dominationStableAt;

        private static GameObject DominationAreaOwner(GameObject go)
        {
            for (var t = go?.transform; t != null; t = t.parent)
            {
                if (DominationMapPolicy.AreaId(t.name) > 0) return t.gameObject;
                if (DominationMapPolicy.Page(t.name)) break;
            }
            return null;
        }

        private static string DominationOwnParam(GameObject go, string key)
        {
            var values = go?.GetComponent<HtjsonNode>()?.GetReplaceParam();
            return values != null && values.TryGetValue(key, out var value) ? value?.ToString() ?? "" : "";
        }

        private static string DominationDuelistPath(GameObject go)
        {
            for (var t = go?.transform; t != null && !DominationMapPolicy.Page(t.name); t = t.parent)
            foreach (string key in new[] { "%datapath%", "%sublooppath%" })
            {
                string path = DominationMapPolicy.DuelistPath(DominationOwnParam(t.gameObject, key));
                if (path != null) return path;
            }
            return null;
        }

        private static string DominationLabel(GameObject area, int number)
        {
            string title = Loc.Get("domination_area", number);
            // Only read the active native labels inside this node. No type-enum
            // guesses, shared loop path, or neighbouring character names.
            var native = AccessibleUiText.ReadParts(area).Where(t => !string.IsNullOrWhiteSpace(t)
                && t != "Button" && t != "div" && t != area.name).Distinct().ToArray();
            if (native.Length > 0) title += "，" + string.Join("，", native);
            var canMove = DominationMapPolicy.Flag(DominationOwnParam(area, "%canmove%"));
            return canMove.HasValue ? Loc.Get(canMove.Value ? "domination_available" : "domination_unavailable", title) : title;
        }

        private bool ClickDomination(GameObject root, GameObject target, GameObject area,
            bool exactOwner = false)
        {
            if (_screenRoot != root || !LabelExtractor.IsAlive(target) || !target.activeInHierarchy
                || GameStateTracker.CurrentScreen == GameScreen.Dialog) return false;
            RevealArenaItem(target);
            Canvas.ForceUpdateCanvases();
            var rect = target.transform.TryCast<RectTransform>();
            var system = EventSystem.current;
            if (rect == null || system == null) return false;
            var canvas = target.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var center = rect.rect.center;
            // The confirmed native challenge is the broad parent row, with an
            // independent info button on the right. Probe only the main body.
            if (exactOwner) center.x -= rect.rect.width * 0.25f;
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(center));
            if (point.x < 0 || point.x >= Screen.width || point.y < 0 || point.y >= Screen.height) return false;
            var data = new PointerEventData(system) { position = point, pressPosition = point,
                button = PointerEventData.InputButton.Left, pointerId = -1, eligibleForClick = true };
            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            system.RaycastAll(data, hits);
            if (hits.Count == 0 || hits[0].gameObject == null) return false;
            var hit = hits[0].gameObject;
            if (!hit.transform.IsChildOf(target.transform)) return false;
            var owner = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            if (owner == null || (exactOwner && owner != target) || (area != null ? DominationAreaOwner(owner) != area
                : owner != target && !owner.transform.IsChildOf(target.transform))) return false;
            // Dispatch the verified native map-node action.
            data.pointerCurrentRaycast = hits[0]; data.pointerPressRaycast = hits[0]; data.pointerPress = owner;
            ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(owner, data, ExecuteEvents.pointerClickHandler);
            return true;
        }

        private bool SubmitDominationArea(GameObject root, GameObject area, string expectedArea)
        {
            // Off-screen nodes are still bound to the same native map action.
            // Submit this exact button, rather than clicking an unrelated
            // object at the clipped coordinates or firing a duel row.
            if (_screenRoot != root || area == null || !area.activeInHierarchy
                || !area.transform.IsChildOf(root.transform)
                || GameStateTracker.CurrentScreen == GameScreen.Dialog
                || !DominationMapPolicy.CanSubmitMapArea(root.name, area.name, expectedArea,
                    DominationOwnParam(area, "%currentarea%"), DominationOwnParam(area, "%canmove%")))
                return false;
            var button = area.GetComponent<ButtonWidget>()?.button as Button ?? area.GetComponent<Button>();
            var system = EventSystem.current;
            if (button == null || system == null || !button.isActiveAndEnabled || !button.IsInteractable()
                || DominationAreaOwner(button.gameObject) != area) return false;

            button.OnSubmit(new BaseEventData(system));
            DebugLogger.Log(LogCategory.Handler, "DominationMap", $"Submitted native area {expectedArea} without a screen hit.");
            return true;
        }

        private static string DominationSignature(GameObject root)
            => string.Join("|", root.GetComponentsInChildren<Selectable>(false)
                .Where(s => DominationDuelistPath(s.gameObject) != null)
                .Select(s => s.GetInstanceID() + ":" + AccessibleUiText.Read(s.gameObject))) + "|"
                + string.Join("|", root.GetComponentsInChildren<HtjsonNode>(false)
                    .Where(n => DominationMapPolicy.AreaId(n.name) > 0)
                    .Select(n => n.name + ":" + DominationOwnParam(n.gameObject, "%canmove%")));

        private static bool CanUseDominationRow(GameObject row)
        {
            var button = row?.GetComponent<Selectable>();
            return row != null && row.activeInHierarchy && button != null && button.isActiveAndEnabled && button.IsInteractable();
        }

        private static GameObject DominationChallengeRow(GameObject info, string path)
        {
            if (info == null || info.name != "btn") return null;
            for (var t = info.transform.parent; t != null && !DominationMapPolicy.Page(t.name); t = t.parent)
            {
                var row = t.gameObject;
                if (DominationMapPolicy.DistinctDuelControls(t.name, DominationDuelistPath(row), info.name, path,
                        info.transform.IsChildOf(t)) && row.GetComponent<Selectable>() != null)
                    return row;
            }
            return null;
        }

        private static string DominationChallengeLabel(GameObject row, string name)
        {
            var cost = DominationMapPolicy.ChallengeAp(AccessibleUiText.ReadParts(row));
            string label = cost.HasValue ? Loc.Get("domination_challenge_ap", name, cost.Value)
                : Loc.Get("domination_challenge", name);
            return CanUseDominationRow(row) ? label : Loc.Get("domination_challenge_unavailable", label);
        }

        private void ApplyDominationMap(GameObject root)
        {
            if (!DominationMapPolicy.Page(root?.name)) return;
            if (_dominationRoot != root) { _dominationSelectedArea = null; _dominationRestoreKey = null; }
            _dominationRoot = root;
            var areas = root.GetComponentsInChildren<Selectable>(false).Select(s => s.gameObject)
                .Where(g => DominationMapPolicy.Matches(g.name, DominationOwnParam(g, "%currentarea%")))
                .Distinct().OrderBy(g => DominationMapPolicy.AreaId(g.name)).ToArray();
            _items.RemoveAll(i => i.Go != null && (DominationAreaOwner(i.Go) != null
                || i.Go.GetComponentInParent<Scrollbar>() != null));
            for (int index = 0; index < areas.Length; index++)
            {
                var area = areas[index]; int number = index + 1;
                string nativeId = DominationOwnParam(area, "%currentarea%");
                string key = "domination:area:" + nativeId;
                Func<string> label = () => DominationLabel(area, number);
                _items.Add(new ScreenItem { Go = area, Type = ItemType.Button, RoomKey = key,
                    Label = label(), LiveLabel = label,
                    NativeAction = () => {
                        string liveArea = DominationOwnParam(area, "%currentarea%");
                        if (liveArea != nativeId || !DominationMapPolicy.Matches(area.name, liveArea))
                        { ScreenReader.Say(Loc.Get("screen_rescan")); return; }
                        if (DominationMapPolicy.Flag(DominationOwnParam(area, "%canmove%")) == false)
                        {
                            ScreenReader.Say(Loc.Get("domination_unavailable", Loc.Get("domination_area", number)));
                            return;
                        }
                        if (!ClickDomination(root, area, area) && !SubmitDominationArea(root, area, nativeId))
                        { ScreenReader.Say(Loc.Get("screen_click_error")); return; }
                        _dominationSelectedArea = Loc.Get("domination_area", number);
                        _dominationRestoreKey = key; _dominationFollowDuelists = true;
                        _tabRescanDelay = 0.65f;
                    } });
            }
            // Generic screen dedup keeps the small info button and drops its
            // similarly labelled parent. Recover that native row separately.
            var duelistItems = _items.Where(i => i.Go != null && DominationDuelistPath(i.Go) != null)
                .GroupBy(i => DominationDuelistPath(i.Go)).ToArray();
            foreach (var group in duelistItems)
            {
                var item = group.OrderByDescending(i => i.Go.name == "btn").First();
                foreach (var duplicate in group.Where(i => i != item).ToArray()) _items.Remove(duplicate);
                string path = group.Key; var target = item.Go;
                string native = AccessibleUiText.Read(target);
                if (!string.IsNullOrWhiteSpace(native)) item.Label = LabelExtractor.StripRichText(native);
                string name = item.Label;
                var challenge = DominationChallengeRow(target, path);
                item.LiveLabel = () => DialogHandler.KnownDominationSupport(path, name)
                    ? Loc.Get("domination_support_entry", name)
                    : challenge != null ? Loc.Get("domination_duelist_info", name) : name;
                item.Label = item.LiveLabel();
                item.RoomKey = "domination:duelist:" + path + (challenge != null ? ":info" : "");
                item.NativeAction = () => {
                    DialogHandler.TrackDominationCharacter(root, path, name);
                    if (DominationDuelistPath(target) != path || !ClickDomination(root, target, null))
                    {
                        DialogHandler.CancelDominationSupport();
                        ScreenReader.Say(Loc.Get("screen_click_error"));
                    }
                };
                if (challenge != null)
                {
                    Func<string> challengeLabel = () => DominationChallengeLabel(challenge, name);
                    // Place info first: the post-area auto-focus must not
                    // turn a repeated Enter into a challenge that spends AP.
                    _items.Insert(_items.IndexOf(item) + 1, new ScreenItem
                    {
                        Go = challenge, Type = ItemType.Button, Label = challengeLabel(), LiveLabel = challengeLabel,
                        RoomKey = "domination:duelist:" + path + ":challenge",
                        NativeAction = () => {
                            DialogHandler.CancelDominationSupport();
                            if (DominationDuelistPath(target) != path || DominationChallengeRow(target, path) != challenge
                                || !CanUseDominationRow(challenge) || !ClickDomination(root, challenge, null, exactOwner: true))
                                ScreenReader.Say(Loc.Get("screen_click_error"));
                        }
                    });
                    DebugLogger.Log(LogCategory.Handler, "DominationMap", $"Separate actions {path}: {item.Label}; {challengeLabel()}");
                }
            }
            foreach (var item in _items)
            {
                string key = DominationMapPolicy.ButtonKey(item.Go?.name);
                if (key != null) item.Label = Loc.Get(key);
            }
            // Areas before their exposed duelists, then the native menu controls.
            var mapItems = _items.Where(i => i.RoomKey?.StartsWith("domination:", StringComparison.Ordinal) == true).ToArray();
            _items.RemoveAll(i => mapItems.Contains(i));
            _items.InsertRange(0, mapItems.OrderBy(i => i.RoomKey.StartsWith("domination:area:", StringComparison.Ordinal) ? 0 : 1));
            _dominationSignature = DominationSignature(root); _dominationPending = null;
            DebugLogger.Log(LogCategory.Handler, "DominationMap", $"areas={areas.Length}, duelists={duelistItems.Length}, items={_items.Count}");
        }

        private void PollDominationMap()
        {
            if (!_scanned || _screenRoot != _dominationRoot || _dominationRoot == null
                || GameStateTracker.CurrentScreen == GameScreen.Dialog || Time.unscaledTime < _dominationPollAt) return;
            _dominationPollAt = Time.unscaledTime + 0.4f;
            string signature = DominationSignature(_dominationRoot);
            if (signature == _dominationSignature) { _dominationPending = null; return; }
            if (_dominationPending != signature)
            { _dominationPending = signature; _dominationStableAt = Time.unscaledTime + 0.3f; return; }
            if (Time.unscaledTime < _dominationStableAt || _tabRescanDelay >= 0f) return;
            _dominationRestoreKey ??= _focusIndex >= 0 && _focusIndex < _items.Count ? _items[_focusIndex].RoomKey : null;
            _tabRescanDelay = 0.1f;
        }

        private bool RestoreDominationFocus()
        {
            if (!DominationMapPolicy.Page(_screenRoot?.name) || _dominationRestoreKey == null) return false;
            const string areaPrefix = "domination:area:";
            string area = _dominationRestoreKey.StartsWith(areaPrefix, StringComparison.Ordinal)
                ? _dominationRestoreKey.Substring(areaPrefix.Length) : null;
            int index = _dominationFollowDuelists && area != null
                ? _items.FindIndex(i => i.Go != null && DominationMapPolicy.DuelistInArea(DominationDuelistPath(i.Go), area)) : -1;
            if (index < 0) index = _items.FindIndex(i => i.RoomKey == _dominationRestoreKey);
            _dominationRestoreKey = null;
            bool selected = _dominationFollowDuelists; _dominationFollowDuelists = false;
            if (index < 0) return false;
            _focusIndex = index;
            if (selected && _dominationSelectedArea != null)
                ScreenReader.Say(Loc.Get("friend_tab_selected", _dominationSelectedArea));
            AnnounceCurrentItem(queued: selected);
            return true;
        }
    }
}
