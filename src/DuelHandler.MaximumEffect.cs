using Il2CppYgomGame.Duel;
using MelonLoader;
using UnityEngine;

namespace DuelLinksAccess
{
    public partial class DuelHandler
    {
        private int _maximumDialogId = -1;
        private int _maximumAnnouncedIndex = -1;
        private string _maximumAnnouncedName = "";
        private string _maximumAnnouncedText = "";
        private int _maximumRequestedIndex = -1;
        private int _maximumWaitFrames;

        internal static bool IsMaximumEffectOpen(SelectMaxEffectDialog dialog)
            => dialog?.gameObject?.activeInHierarchy == true
                && dialog.content?.activeInHierarchy == true;

        private void ResetMaximumEffect()
        {
            _maximumDialogId = -1;
            _maximumAnnouncedIndex = -1;
            _maximumAnnouncedName = "";
            _maximumAnnouncedText = "";
            _maximumRequestedIndex = -1;
            _maximumWaitFrames = 0;
        }

        private static int MaximumEffectMask(SelectMaxEffectDialog dialog, int count)
        {
            var active = dialog.activate;
            var cards = dialog.card;
            int mask = 0;
            for (int i = 0; i < count && active != null && i < active.Length; i++)
                if (active[i] && cards[i]?.activeInHierarchy == true)
                    mask |= 1 << i;
            return mask;
        }

        private void ReadMaximumEffect(SelectMaxEffectDialog dialog, int count, int mask, bool intro)
        {
            int index = dialog.selectedIdx;
            string name = StripText(dialog.cardName);
            string description = StripText(dialog.effectText);
            _maximumAnnouncedIndex = index;
            _maximumAnnouncedName = name;
            _maximumAnnouncedText = description;
            string item = index >= 0 && index < count
                ? Loc.Get("duel_max_effect_item", index + 1, count, name, description,
                    MaximumEffectPolicy.IsAvailable(mask, index, count)
                        ? Loc.Get("duel_max_effect_available") : Loc.Get("duel_max_effect_disabled"))
                : Loc.Get("duel_effect_unavailable");
            if (intro)
                ScreenReader.Say($"{StripText(dialog.infoText)} {item} {Loc.Get("duel_max_effect_keys")}");
            else
                ScreenReader.Say(item);
        }

        private bool HandleMaximumEffectDialog()
        {
            try
            {
                var dialog = DuelClient.instance?.worker2d?.selMaxEffDialog;
                if (!IsMaximumEffectOpen(dialog))
                {
                    if (_maximumDialogId != -1) ResetMaximumEffect();
                    return false;
                }

                // Never send modal navigation through to the board or tutorial arrow.
                IsConfirmationActive = true;
                int count = System.Math.Min(3, dialog.card?.Length ?? 0);
                int mask = MaximumEffectMask(dialog, count);
                int id = dialog.GetInstanceID();
                if (_maximumDialogId != id)
                {
                    ResetMaximumEffect();
                    _maximumDialogId = id;
                    ReadMaximumEffect(dialog, count, mask, true);
                    MelonLogger.Msg($"[MaximumEffect] open choices={count} selectable=0x{mask:X} selected={dialog.selectedIdx}");
                }

                if (_maximumWaitFrames > 0)
                {
                    if (dialog.selectedIdx == _maximumRequestedIndex)
                    {
                        _maximumWaitFrames = 0;
                        ReadMaximumEffect(dialog, count, mask, false);
                    }
                    else if (--_maximumWaitFrames == 0)
                    {
                        ScreenReader.Say(Loc.Get("duel_effect_mismatch"));
                        MelonLogger.Msg($"[MaximumEffect] selection did not change target={_maximumRequestedIndex} actual={dialog.selectedIdx}");
                    }
                }

                int direction = 0;
                if (InputManager.TryConsumeKeyDownOrRepeat(KeyCode.UpArrow)
                    || InputManager.TryConsumeKeyDownOrRepeat(KeyCode.LeftArrow)) direction = -1;
                else if (InputManager.TryConsumeKeyDownOrRepeat(KeyCode.DownArrow)
                    || InputManager.TryConsumeKeyDownOrRepeat(KeyCode.RightArrow)) direction = 1;
                if (direction != 0)
                {
                    int target = MaximumEffectPolicy.Move(mask, count, dialog.selectedIdx, direction);
                    if (target < 0)
                        ScreenReader.Say(Loc.Get("duel_effect_unavailable"));
                    else if (target == dialog.selectedIdx)
                    {
                        _maximumRequestedIndex = target;
                        _maximumWaitFrames = 0;
                        ReadMaximumEffect(dialog, count, mask, false);
                    }
                    else
                    {
                        _maximumRequestedIndex = target;
                        _maximumWaitFrames = 30;
                        dialog.OnSelectCard(target);
                        MelonLogger.Msg($"[MaximumEffect] requested native choice={target}");
                    }
                    return true;
                }

                if (InputManager.TryConsumeKeyDown(KeyCode.V))
                {
                    if (_maximumWaitFrames > 0) ScreenReader.Say(Loc.Get("duel_effect_mismatch"));
                    else ReadMaximumEffect(dialog, count, mask, false);
                    return true;
                }

                if (InputManager.TryConsumeKeyDown(KeyCode.Return)
                    || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter)
                    || InputManager.TryConsumeKeyDown(KeyCode.Space))
                {
                    int index = dialog.selectedIdx;
                    bool current = index == _maximumAnnouncedIndex
                        && string.Equals(_maximumAnnouncedName, StripText(dialog.cardName), System.StringComparison.Ordinal)
                        && EffectChoicePolicy.DescriptionMatches(_maximumAnnouncedText, StripText(dialog.effectText));
                    if (!MaximumEffectPolicy.CanConfirm(mask, count, index, _maximumRequestedIndex,
                        current, dialog.okButton?.gameObject?.activeInHierarchy == true
                            && dialog.okButton.IsInteractable(),
                        _maximumWaitFrames > 0, dialog.OnFinished != null))
                    {
                        if (!_maximumAnnouncedText.Equals(StripText(dialog.effectText), System.StringComparison.Ordinal) && _maximumWaitFrames == 0
                            && (_maximumRequestedIndex < 0 || _maximumRequestedIndex == index))
                            ReadMaximumEffect(dialog, count, mask, false);
                        else ScreenReader.Say(Loc.Get("duel_max_effect_not_confirmed"));
                        return true;
                    }
                    MelonLogger.Msg($"[MaximumEffect] confirm native choice={index}");
                    int player = dialog.player;
                    int locate = dialog.position;
                    int centerUid = dialog.uid != null && dialog.uid.Length > 0 ? dialog.uid[0] : 0;
                    dialog.OnClickOk();
                    _fieldNav.RememberTutorialMaximumCard(player, locate, centerUid);
                    // Let the game's actual activation message announce success.
                    return true;
                }

                if (InputManager.TryConsumeKeyDown(KeyCode.Escape))
                {
                    dialog.OnBack();
                    return true;
                }
                return true;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log(LogCategory.Game, "DuelHandler", $"Maximum effect menu: {ex.Message}");
                return IsConfirmationActive;
            }
        }
    }
}