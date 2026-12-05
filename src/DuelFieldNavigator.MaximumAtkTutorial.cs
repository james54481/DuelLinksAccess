using Il2CppYgomGame.Duel;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class DuelFieldNavigator
    {
        private int _maximumAtkInspectedUid;
        // The mouse trace opens ordinary CardCommand/ CardInfo via OnTapLocator.
        // This lesson doesn't take a duel command. Its stale arrow points at
        // the previous effect confirmation, so don't route this Enter there.
        private bool TryInspectTutorialMaximumAtk(int player, int locate, int index)
        {
            bool ownsStep = false;
            try
            {
                if (GameStateTracker.CurrentScreen != GameScreen.Duel) return false;
                var client = DuelClient.instance;
                var worker = client?.worker2d;
                var work = DuelClient.GetTutorialWork();
                var banner = worker?.msgWndTuto?.message;
                if (work == null || worker == null || banner == null || !banner.isActiveAndEnabled
                    || !MaximumAtkTutorialPolicy.IsStep(banner.text, work.LookCardPos)) return false;
                ownsStep = true;

                var card = DuelState.GetFieldCard(player, locate, index);
                if (!card.HasValue || !MaximumAtkTutorialPolicy.IsCard(player == PlayerMe,
                    locate, index, card.Value.UniqueId, card.Value.Atk, work.GetCommandMask(player, locate, index))
                    || worker.curInputType != Engine.MenuActType.MainPhase
                    || !client.isWaitInput
                    || worker.selMaxEffDialog?.gameObject?.activeInHierarchy == true)
                {
                    ScreenReader.Say(Loc.Get("duel_no_actions"));
                    return true;
                }

                var menu = worker.cardCom;
                if (menu == null) return true;
                var info = menu.cardInfo;
                bool sameBinding = menu.cmdPlayer == player && menu.cmdPosition == locate && menu.cmdIndex == index;
                bool visible = info?.gameObject?.activeInHierarchy == true;
                bool infoBinding = info != null && info.curPlayer == player
                    && info.curPosition == locate && info.curIndex == index;
                string displayedName = LabelExtractor.NormalizeWhitespace(
                    SpeechTextFormatter.StripRichText(info?.cardName?.text));
                bool verifiedInfo = MaximumAtkTutorialPolicy.MatchesInspection(
                    LabelExtractor.NormalizeWhitespace(card.Value.Name), displayedName, sameBinding && infoBinding, visible);
                if (!verifiedInfo || _maximumAtkInspectedUid != card.Value.UniqueId)
                {
                    if ((menu.IsDisp || visible) && !sameBinding)
                    {
                        MelonLogger.Msg("[MaximumAtkTutorial] another native card info is open; no replacement");
                        return true;
                    }
                    if (menu._OnClose_k__BackingField == null || menu._OnDoCommand_k__BackingField == null)
                    {
                        MelonLogger.Msg("[MaximumAtkTutorial] native callbacks not bound; no inspection opened");
                        return true;
                    }
                    // Successful mouse trace: OnTapLocator -> CardCommand.Open.
                    // The bare locator call does not open this non-command
                    // view from keyboard input. Open only the native info
                    // popup with an empty command mask; never finish the lesson.
                    MelonLogger.Msg($"[MaximumAtkTutorial] opening native info uid={card.Value.UniqueId} cid={card.Value.CardDbId} mask=0");
                    menu.Open(card.Value.UniqueId, 0, player, locate, index, index);
                    _maximumAtkInspectedUid = card.Value.UniqueId;
                    return true;
                }

                // Only an explicit second Enter, with the correct native popup
                // still displayed and its ATK text actually visible, can click.
                var label = info.atk3;
                if (label == null || !label.isActiveAndEnabled || label.color.a <= 0.01f
                    || !MaximumAtkTutorialPolicy.MatchesLabel(label.text, card.Value.Atk))
                {
                    MelonLogger.Msg($"[MaximumAtkTutorial] native ATK label not verified uid={card.Value.UniqueId} name={displayedName} text={label?.text}");
                    return true;
                }
                var rect = label.rectTransform;
                var canvas = label.GetComponentInParent<Canvas>()?.rootCanvas;
                if (rect == null || canvas == null || rect.rect.width <= 0 || rect.rect.height <= 0)
                    return true;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null : canvas.worldCamera;
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && camera == null) return true;
                var world = rect.TransformPoint(rect.rect.center);
                if (camera != null && camera.WorldToScreenPoint(world).z <= 0) return true;
                var point = RectTransformUtility.WorldToScreenPoint(camera, world);
                if (!TutorialArrowPolicy.IsWithinViewport(point.x, point.y, Screen.width, Screen.height))
                    return true;
                bool sent = Main.ClickViaHardwareMouse(point, "MaximumAtkTutorial", requireForeground: true);
                MelonLogger.Msg($"[MaximumAtkTutorial] visible value click sent={sent} uid={card.Value.UniqueId}");
                return true;
            }
            catch (System.Exception ex)
            {
                MelonLogger.Warning($"[MaximumAtkTutorial] inspection unavailable: {ex.Message}");
                return ownsStep;
            }
        }
    }
}
