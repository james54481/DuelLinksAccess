using Il2CppYgomGame.Duel;
using Il2CppYgomGame.Menu;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    // james54481, 2026-12-04: bounded, read-only snapshot on an explicit
    // diagnostic key. No native hooks, state writes, clicks or completion calls.
    internal static class DuelTutorialSnapshot
    {
        internal static void Capture(TutorialArrowViewController arrow)
        {
            try
            {
                var work = DuelClient.GetTutorialWork();
                if (work == null) return;
                var client = DuelClient.instance;
                var worker = client?.worker2d;
                MelonLogger.Msg($"[TutorialSnapshot] arrow={arrow != null} input={worker?.curInputType} wait={client?.isWaitInput} look={work.LookCardPos} phase=0x{work.MovablePhase:X} actionBound={work.action != null}");
                if (arrow != null)
                {
                    var target = Main.GetIpclickGO(arrow);
                    MelonLogger.Msg($"[TutorialSnapshot] arrowReady={arrow.IsInputEnable()} swipe={arrow.isSwipe} uiTarget={Path(target)} uiActive={target?.activeInHierarchy} physics={Path(arrow.physicTarget)} display={Path(arrow.dispTarget)}");
                }
                int count = 0;
                if (work.comBit != null)
                    foreach (var item in work.comBit)
                    {
                        if (count++ >= 16) break;
                        MelonLogger.Msg($"[TutorialSnapshot] mask key=0x{item.Key:X} value=0x{item.Value:X}");
                    }
                if (worker == null) return;
                MelonLogger.Msg($"[TutorialSnapshot] banner={worker.msgWndTuto?.message?.text} info={worker.infoMsg?.infoText?.text} maxDialogActive={worker.selMaxEffDialog?.gameObject?.activeInHierarchy}");
                count = 0;
                if (client?.gameObject == null) return;
                foreach (var text in client.gameObject.GetComponentsInChildren<Text>(false))
                {
                    if (text == null || !text.isActiveAndEnabled || text.color.a <= 0.01f) continue;
                    string value = text.text;
                    if (string.IsNullOrEmpty(value) || value.IndexOf("ATK", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (count++ >= 20) break;
                    if (value.Length > 300) value = value.Substring(0, 300);
                    MelonLogger.Msg($"[TutorialSnapshot] visibleATK path={Path(text.gameObject)} text={value}");
                }
            }
            catch (System.Exception ex)
            {
                MelonLogger.Msg($"[TutorialSnapshot] unavailable: {ex.GetType().Name}");
            }
        }

        private static string Path(GameObject go)
        {
            if (go == null) return "null";
            string path = go.name;
            var parent = go.transform.parent;
            for (int i = 0; parent != null && i < 7; i++, parent = parent.parent)
                path += " <- " + parent.name;
            return path;
        }
    }
}
