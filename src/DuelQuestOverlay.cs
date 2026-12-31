using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MelonLoader;
using Il2CppYgomGame.DuelQuest;
using Il2CppYgomGame.Utility;
using Il2CppYgomSystem.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DuelLinksAccess
{
    // This is the native Duel Quest post-duel animation, not a generic result or dialog.
    // Do not inspect future floor rewards, interrupt animations, or confirm without a key.
    internal static class DuelQuestOverlay
    {
        private sealed class Binding
        {
            internal DuelQuestItem Item;
            internal string Name;
            internal string Keys;
        }

        private static readonly Dictionary<int, Binding> Bindings = new();
        private static DuelQuestDialogViewController _current;
        private static int _id;
        private static float _poll, _click;
        private static string _lastSpeech, _lastTrace;
        private static bool _ready;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            foreach (var method in new[] { nameof(DuelQuestItem.InitItem), nameof(DuelQuestItem.SetData) })
            {
                var target = AccessTools.Method(typeof(DuelQuestItem), method,
                    new[] { typeof(Il2CppSystem.Object), typeof(bool), typeof(bool) });
                if (target != null)
                    harmony.Patch(target, postfix: new HarmonyMethod(typeof(DuelQuestOverlay), nameof(Capture)));
            }
            var reward = AccessTools.Method(typeof(DuelQuestDialogViewController),
                nameof(DuelQuestDialogViewController.TreasureBoxAddItem), new[] { typeof(Il2CppSystem.Object) });
            if (reward != null)
                harmony.Patch(reward, postfix: new HarmonyMethod(typeof(DuelQuestOverlay), nameof(CaptureEarnedReward)));
        }

        // Record only the actual collected reward argument, never inspect other
        // floors, pending rewards or options. The native widget still determines
        // which entry and quantity are visible.
        private static void CaptureEarnedReward(DuelQuestDialogViewController __instance, Il2CppSystem.Object __0)
        {
            try
            {
                if (__instance == null || !__instance.gameObject.activeInHierarchy) return;
                MelonLogger.Msg("[DuelQuest] collected native reward: " + Describe(__0, 0));
            }
            catch (Exception e) { MelonLogger.Msg("[DuelQuest] collected reward diagnostic unavailable: " + e.Message); }
        }

        private static string Describe(Il2CppSystem.Object raw, int depth)
        {
            if (ReferenceEquals(raw, null)) return "null";
            try
            {
                var kind = raw.GetIl2CppType()?.Name ?? "?";
                if (depth < 2)
                {
                    var dict = raw.TryCast<Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>>();
                    if (dict != null)
                    {
                        var pairs = new List<string>();
                        var en = dict.GetEnumerator();
                        while (en.MoveNext() && pairs.Count < 16)
                            pairs.Add(en.Current.Key + "=" + Describe(en.Current.Value, depth + 1));
                        return "{" + string.Join(",", pairs) + "}";
                    }
                }
                if (kind == "Int32") return "Int32:" + raw.Unbox<int>();
                if (kind == "Int64") return "Int64:" + raw.Unbox<long>();
                if (kind == "String")
                {
                    var value = raw.ToString() ?? "";
                    return "String:" + (value.Length > 120 ? value.Substring(0, 120) : value);
                }
                return kind;
            }
            catch (Exception e) { return "unavailable:" + e.GetType().Name; }
        }

        private static string ResolveNativeId(Il2CppSystem.Object raw, bool legacyAllowed)
        {
            if (ReferenceEquals(raw, null)) return null;
            try
            {
                var iid = new ItemUtil.ItemID(raw);
                if (!iid.IsError())
                {
                    var name = LabelExtractor.StripRichText(ItemUtil.GetName(iid));
                    if (!string.IsNullOrWhiteSpace(name) && !LabelExtractor.IsPlaceholderText(name)) return name;
                }
            }
            catch { }
            // Existing result rewards use ItemUtil.GetName(int) for legacy
            // item identifiers. Only an explicitly named item-id field permits it.
            if (legacyAllowed)
            {
                try
                {
                    var kind = raw.GetIl2CppType()?.Name;
                    int id = kind == "Int32" ? raw.Unbox<int>()
                        : kind == "Int64" && raw.Unbox<long>() <= int.MaxValue && raw.Unbox<long>() > 0
                            ? (int)raw.Unbox<long>() : 0;
                    if (id <= 0) return null;
                    var name = LabelExtractor.StripRichText(ItemUtil.GetName(id));
                    if (!string.IsNullOrWhiteSpace(name) && !LabelExtractor.IsPlaceholderText(name)) return name;
                }
                catch { }
            }
            return null;
        }

        private static void Capture(DuelQuestItem __instance, Il2CppSystem.Object __0)
        {
            try
            {
                if (__instance == null) return;
                var id = __instance.GetInstanceID();
                Bindings.Remove(id);
                if (ReferenceEquals(__0, null)) return;
                var dict = __0.TryCast<Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>>();
                string name = null, keys = Describe(__0, 0);
                if (dict != null)
                {
                    var en = dict.GetEnumerator();
                    while (en.MoveNext())
                    {
                        var key = en.Current.Key?.Replace("_", "").ToLowerInvariant();
                        if (key != "iid" && key != "itemid") continue;
                        name = ResolveNativeId(en.Current.Value, key == "itemid");
                        if (name != null) break;
                    }
                }
                if (Bindings.Count >= 384) Bindings.Clear();
                Bindings[id] = new Binding { Item = __instance, Name = name, Keys = keys };
            }
            catch { }
        }

        private static DuelQuestDialogViewController Find()
        {
            var managers = ViewControllerManager.namedManager;
            if (managers == null) return null;
            GameObject content = null;
            foreach (string manager in new[] { "dialog", "dialogbase", "content" })
            {
                if (!managers.TryGetValue(manager, out var m)) continue;
                var go = m?.GetStackTopViewController()?.gameObject;
                if (go == null || !go.activeInHierarchy) continue;
                var vc = go.GetComponent<DuelQuestDialogViewController>();
                if (vc != null && vc.isActiveAndEnabled) return vc;
                if (manager == "content") content = go;
                else if (go.name != "DialogManager") return null;
            }
            // The recorded animation over ResultBasePage did not register as a generic dialog.
            if (content == null || content.name != "ResultBasePage") return null;
            var candidates = Resources.FindObjectsOfTypeAll<DuelQuestDialogViewController>()
                .Where(vc => vc != null && vc.isActiveAndEnabled && vc.gameObject.activeInHierarchy).Take(2).ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }

        private static bool Owns(GameObject target, GameObject root)
            => target != null && root != null && (target == root || target.transform.IsChildOf(root.transform));

        private static GameObject TopHit(Vector2 point)
        {
            if (EventSystem.current == null) return null;
            var pointer = new PointerEventData(EventSystem.current) { position = point };
            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static bool Ready(DuelQuestDialogViewController vc, out Vector2 point)
        {
            point = default;
            var button = vc?.button;
            if (button == null || !button.gameObject.activeInHierarchy || !button.IsInteractable()) return false;
            bool sprite = vc.activeButtonImage == null || button.image == null
                || button.image.sprite == vc.activeButtonImage;
            return Main.TryGetUiScreenPos(button.gameObject, out point)
                && DuelQuestPolicy.CanConfirm(true, true, sprite, Owns(TopHit(point), button.gameObject));
        }

        private static string Visible(Text t) => t != null && t.gameObject.activeInHierarchy
            ? LabelExtractor.StripRichText(t.text ?? "").Trim() : "";

        private static string Read(DuelQuestDialogViewController vc, bool ready)
        {
            var parts = new List<string> { Loc.Get("duel_quest_heading") };
            string score = Visible(vc.scoreText), floors = Visible(vc.scoreText2);
            if (DuelQuestPolicy.Score(score) is int value) parts.Add(Loc.Get("duel_quest_score", value));
            else if (!string.IsNullOrWhiteSpace(score)) parts.Add(score);
            if (DuelQuestPolicy.Floors(floors) is (int from, int to)) parts.Add(Loc.Get("duel_quest_floors", from, to));
            else if (!string.IsNullOrWhiteSpace(floors) && floors != score) parts.Add(floors);
            var trace = new List<string>();
            var content = vc.treasureBoxContent;
            if (content != null && content.activeInHierarchy)
            {
                foreach (var item in content.GetComponentsInChildren<DuelQuestItem>(false))
                {
                    if (item == null || !item.gameObject.activeInHierarchy) continue;
                    var quantity = DuelQuestPolicy.Quantity(Visible(item.num));
                    if (!quantity.HasValue) continue;
                    string name = null, keys = "no native binding";
                    if (Bindings.TryGetValue(item.GetInstanceID(), out var b) && b.Item == item)
                    { name = b.Name; keys = b.Keys; }
                    trace.Add($"qty={quantity};name={name ?? "?"};data={keys}");
                    parts.Add(name == null ? Loc.Get("duel_quest_reward_unknown", quantity.Value)
                        : Loc.Get("duel_quest_reward", name, quantity.Value));
                }
            }
            foreach (var text in new[] { Visible(vc.commentsMessage), Visible(vc.friendMessage) })
                if (!string.IsNullOrWhiteSpace(text) && !parts.Contains(text)) parts.Add(text);
            if (ready) parts.Add(Loc.Get("duel_quest_confirm"));
            else parts.Add(Loc.Get("duel_quest_wait"));
            string diag = $"score={score};floors={floors};ready={ready};rewards={string.Join("|", trace)}";
            if (_lastTrace != diag || Main.DebugMode)
            {
                _lastTrace = diag;
                MelonLogger.Msg("[DuelQuest] " + diag);
            }
            return string.Join(". ", parts);
        }

        internal static bool Update()
        {
            try
            {
                var now = Time.unscaledTime;
                if (now >= _poll || (_current != null && !_current.gameObject.activeInHierarchy))
                {
                    _poll = now + 0.25f;
                    _current = Find();
                }
                if (_current == null)
                {
                    _id = 0; _lastSpeech = _lastTrace = null; _ready = false;
                    return false;
                }
                var vc = _current;
                int id = vc.GetInstanceID();
                if (id != _id) { _id = id; _ready = false; _lastSpeech = null; _lastTrace = null; }
                bool ready = Ready(vc, out var point);
                bool repeat = InputManager.TryConsumeKeyDown(KeyCode.Tab);
                // Only announce the settled summary once the original button is ready.
                if (_lastSpeech == null || (ready && !_ready) || repeat)
                {
                    var speech = Read(vc, ready);
                    if (repeat || speech != _lastSpeech) ScreenReader.Say(speech);
                    _lastSpeech = speech;
                }
                _ready = ready;
                bool confirm = InputManager.TryConsumeKeyDown(KeyCode.Return)
                    || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter)
                    || InputManager.TryConsumeKeyDown(KeyCode.Space);
                if (confirm && ready && now >= _click)
                {
                    var live = Find();
                    if (live == vc && Ready(vc, out point))
                    {
                        _click = now + 0.55f;
                        Main.ClickViaHardwareMouse(point, "DuelQuest-confirm", requireForeground: true);
                    }
                }
                // Do not let generic ResultBasePage act on controls behind this overlay.
                return true;
            }
            catch (Exception e)
            {
                if (_lastTrace != e.Message)
                {
                    _lastTrace = e.Message;
                    DebugLogger.Log(LogCategory.Handler, "DuelQuest", e.Message);
                }
                _current = null;
                return false;
            }
        }
    }
}