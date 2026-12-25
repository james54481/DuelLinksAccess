using System.Collections.Generic;
using MelonLoader;
using UnityEngine.UI;
using UnityEngine.Events;
using Il2CppYgomGame.Menu;

namespace DuelLinksAccess
{
    public partial class DialogHandler
    {
        // Read serialized native callback arguments only; never click to discover
        // identity, infer from option order, or trust a recycled portrait sprite.
        private static int? ReadTutorialCharacterBinding(Button button, TutorialCharaSelectViewController vc)
        {
            var ids = new HashSet<int>();
            try {
                var calls = button.onClick?.m_PersistentCalls?.m_Calls;
                int count = calls?.Count ?? 0;
                for (int i = 0; i < count; i++)
                {
                    var call = calls[i];
                    if (call == null || call.arguments == null) continue;
                    int? id = TutorialCharacterBindingPolicy.CharacterId(call.methodName,
                        call.m_Mode == PersistentListenerMode.Int,
                        call.target != null && call.target.Pointer == vc.Pointer,
                        call.m_CallState != UnityEventCallState.Off, call.arguments.m_IntArgument);
                    if (id.HasValue) ids.Add(id.Value);
                    DebugLogger.Log(LogCategory.Handler, "TutorialCharacter",
                        $"Persistent binding method={call.methodName} mode={call.m_Mode} targetMatches={call.target != null && call.target.Pointer == vc.Pointer}");
                }
                MelonLogger.Msg($"[TutorialCharacter] preselection listeners={count} verifiedIdentities={ids.Count}");
            }
            catch { MelonLogger.Msg("[TutorialCharacter] preselection binding unavailable"); }
            if (ids.Count != 1) return null;
            foreach (int id in ids) return id;
            return null;
        }
    }
}
