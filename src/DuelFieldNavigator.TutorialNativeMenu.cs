using System.Collections;
using MelonLoader;
using UnityEngine;
using Il2CppYgomGame.Duel;
using Il2CppYgomGame.Menu;

namespace DuelLinksAccess
{
    public partial class DuelFieldNavigator
    {
        private bool _openingTutorialNativeMenu;
        private int _tutorialNativeGeneration;
        private int _tutorialNativeArrowId;
        private uint _tutorialNativeMask;
        private bool _tutorialNativeContinuation;
        private int _tutorialMaximumUid;

        internal void RememberTutorialMaximumCard(int player, int locate, int centerUid)
        {
            if (DuelClient.GetTutorialWork() == null || player != DuelState.MyPlayerNum()) return;
            // The picker carries its native center-card UID independently of the
            // field lookup; require agreement when both are populated.
            var card = TutorialNativeMenuPolicy.IsField(locate) ? DuelState.GetFieldCard(player, locate, 0) : null;
            int uid = card?.UniqueId ?? 0;
            if (centerUid > 0 && uid > 0 && centerUid != uid)
            {
                MelonLogger.Msg($"[TutorialNativeMenu] Maximum identity mismatch field={uid} picker={centerUid} pos={locate}");
                return;
            }
            _tutorialMaximumUid = uid > 0 ? uid : centerUid;
            MelonLogger.Msg($"[TutorialNativeMenu] identified Maximum continuation uid={_tutorialMaximumUid} pos={locate}");
        }

        private static TutorialArrowViewController FindFieldTutorialArrow(bool requireInput = true)
        {
            if (GameStateTracker.CurrentScreen != GameScreen.Duel) return null;
            var managers = Il2CppYgomSystem.UI.ViewControllerManager.namedManager;
            if (managers == null || !managers.TryGetValue("dialog", out var manager)) return null;
            var top = manager?.GetStackTopViewController();
            if (top?.gameObject?.activeInHierarchy != true || top.gameObject.name != "TutorialArrow") return null;
            var arrow = top.TryCast<TutorialArrowViewController>();
            if (arrow == null || arrow.isSwipe || (requireInput && !arrow.IsInputEnable())) return null;
            return arrow;
        }

        // A native tutorial Command button may be hidden because its card menu
        // has not opened. Build that native menu with the tutorial's own mask;
        // do not dispatch an engine command, confirm an EmotionalList, or clear
        // the arrow. A second Enter goes through CardCommand.OnCommand, matching
        // the successful mouse trace from 2026-12-03.
        private bool TryOpenTutorialNativeMenu(int player, int locate, int slot)
        {
            if (GameStateTracker.CurrentScreen != GameScreen.Duel
                || !TutorialNativeMenuPolicy.IsField(locate)) return false;
            bool owned = false;
            try
            {
                var work = DuelClient.GetTutorialWork();
                if (work == null) return false;
                var arrow = FindFieldTutorialArrow(false);
                var target = arrow == null ? null : Main.GetIpclickGO(arrow);
                var menu = DuelClient.instance?.worker2d?.cardCom;
                var owner = target?.GetComponent<DuelCommandButton>()?.GetComponentInParent<CardCommand>(true);
                var card = DuelState.GetFieldCard(player, locate, slot);
                uint mask = work.GetCommandMask(player, locate, slot);

                // The second Maximum activation can have a non-command arrow.
                // Do not use its pooled ListCard as the action button, and do not
                // fall through to direct OnDoCardCommand for this same card.
                bool explicitCommand = owner != null;
                bool continuation = !explicitCommand && TutorialNativeMenuPolicy.IsMaximumContinuation(
                    _tutorialMaximumUid, card?.UniqueId ?? 0, player == DuelState.MyPlayerNum(), locate, slot, mask);
                if (!explicitCommand && !continuation) return false;
                owned = true;
                if (_openingTutorialNativeMenu) return true;
                if (arrow == null || !arrow.IsInputEnable())
                {
                    MelonLogger.Msg($"[TutorialNativeMenu] arrow not ready, continuation={continuation}; no command sent");
                    ScreenReader.Say(Loc.Get("duel_actions_unknown"));
                    return true;
                }
                if (!card.HasValue || menu == null || (!continuation && owner != menu)
                    || !TutorialNativeMenuPolicy.CanOpen(player == DuelState.MyPlayerNum(), locate, slot,
                        card.Value.UniqueId, card.Value.CardDbId, mask,
                        menu._OnClose_k__BackingField != null && menu._OnDoCommand_k__BackingField != null))
                {
                    MelonLogger.Msg($"[TutorialNativeMenu] rejected p={player} pos={locate} index={slot} mask=0x{mask:X} ownerMatches={owner == menu} closeBound={menu?._OnClose_k__BackingField != null} commandBound={menu?._OnDoCommand_k__BackingField != null}");
                    ScreenReader.Say(Loc.Get("duel_no_actions"));
                    return true;
                }
                int uid = card.Value.UniqueId;
                if (menu.IsDisp && !NativeMenuMatches(menu, player, locate, slot, uid))
                {
                    MelonLogger.Msg("[TutorialNativeMenu] another card menu is open; no replacement");
                    ScreenReader.Say(Loc.Get("duel_actions_unknown"));
                    return true;
                }
                _openingTutorialNativeMenu = true;
                int generation = ++_tutorialNativeGeneration;
                int arrowId = arrow.GetInstanceID();
                if (!menu.IsDisp)
                {
                    MelonLogger.Msg($"[TutorialNativeMenu] Open uid={uid} mask=0x{mask:X} p={player} pos={locate} index={slot} continuation={continuation} arrow={target?.name}; awaiting second Enter");
                    menu.Open(uid, (int)mask, player, locate, slot, slot);
                }
                MelonCoroutines.Start(AwaitTutorialNativeMenu(menu, player, locate, slot, uid,
                    mask, arrowId, generation, continuation));
                return true;
            }
            catch (System.Exception ex)
            {
                _openingTutorialNativeMenu = false;
                MelonLogger.Warning($"[TutorialNativeMenu] request failed: {ex.Message}");
                if (owned) ScreenReader.Say(Loc.Get("duel_actions_unknown"));
                return owned;
            }
        }

        private bool TutorialRequestCurrent(int player, int locate, int slot, int uid, uint mask, int arrowId,
            bool continuation, bool requireInput = false)
        {
            try
            {
                var work = DuelClient.GetTutorialWork();
                var arrow = FindFieldTutorialArrow(requireInput);
                if (arrow == null) return false;
                var directTarget = Main.GetIpclickGO(arrow)?.GetComponent<DuelCommandButton>();
                var menu = DuelClient.instance?.worker2d?.cardCom;
                bool matchesCommandArrow = menu != null && directTarget != null
                    && directTarget.GetComponentInParent<CardCommand>(true) == menu
                    && directTarget.cmd == (mask == 8 ? Engine.CommandType.Action : Engine.CommandType.SummonSp);
                bool validArrow = TutorialNativeMenuPolicy.MatchesArrow(
                    continuation, arrow.GetInstanceID() == arrowId, matchesCommandArrow);
                var current = DuelState.GetFieldCard(player, locate, slot);
                bool selected = _navIndex >= 0 && _navIndex < _zoneSlots.Count
                    && _navIndex < _zoneLocates.Count && _zoneSlots[_navIndex] == slot
                    && _zoneLocates[_navIndex] == locate && GetZonePlayer(_currentZone) == player;
                return work != null && current.HasValue && TutorialNativeMenuPolicy.StillCurrent(uid,
                    current.Value.UniqueId, work.GetCommandMask(player, locate, slot), mask,
                    validArrow, selected);
            }
            catch { return false; }
        }

        private IEnumerator AwaitTutorialNativeMenu(CardCommand menu, int player, int locate,
            int slot, int uid, uint mask, int arrowId, int generation, bool continuation)
        {
            try
            {
                for (int frame = 0; frame < 60; frame++)
                {
                    yield return null;
                    if (generation != _tutorialNativeGeneration
                        || !TutorialRequestCurrent(player, locate, slot, uid, mask, arrowId, continuation)) yield break;
                    var arrow = FindFieldTutorialArrow(false);
                    if (arrow == null || !arrow.IsInputEnable()) continue;
                    var command = mask == 8 ? Engine.CommandType.Action : Engine.CommandType.SummonSp;
                    var target = continuation ? FindCardComButton(menu, command)
                        : Main.GetIpclickGO(arrow)?.GetComponent<DuelCommandButton>();
                    if (!NativeMenuMatches(menu, player, locate, slot, uid)
                        || !NativeCommandAvailable(target) || target.cmd != command
                        || target.GetComponentInParent<CardCommand>() != menu) continue;
                    _commands.Clear();
                    _commands.Add(new CommandInfo { Type = command, Label = Loc.Get(CommandLocKey(command)) });
                    _pendingCardCom = menu;
                    _pendingNativeUid = uid;
                    _tutorialNativeArrowId = arrowId;
                    _tutorialNativeMask = mask;
                    _tutorialNativeContinuation = continuation;
                    _inActionMenu = true;
                    _cmdIndex = 0;
                    MelonLogger.Msg($"[TutorialNativeMenu] verified native button uid={uid} command={command}; awaiting user Enter");
                    AnnounceCommand();
                    yield break;
                }
                MelonLogger.Msg("[TutorialNativeMenu] native button was not verified; no command sent");
                ScreenReader.Say(Loc.Get("duel_actions_unknown"));
            }
            finally { if (generation == _tutorialNativeGeneration) _openingTutorialNativeMenu = false; }
        }
    }
}
