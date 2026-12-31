using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppYgomGame.Customize;
using UnityEngine;

namespace DuelLinksAccess {
    internal static class ShopHomeRowBindings {
        private sealed class Bound { internal HomeBgsListRow Row; internal string[] Ids; }
        private static readonly Dictionary<int,Bound> Rows = new();
        internal static void Register(HarmonyLib.Harmony harmony) {
            var method=AccessTools.Method(typeof(HomeBgsListRow),nameof(HomeBgsListRow.SetListener));
            if (method!=null) harmony.Patch(method,postfix:new HarmonyMethod(typeof(ShopHomeRowBindings),nameof(Capture)));
        }
        private static void Capture(HomeBgsListRow __instance,Il2CppSystem.Collections.Generic.List<string> __0) {
            try {
                if (__instance==null) return;
                int key=__instance.GetInstanceID();
                Rows.Remove(key);
                if (__0==null) return;
                if (Rows.Count>=256) Rows.Clear();
                var ids=new string[__0.Count];
                for (int i=0;i<ids.Length;i++) ids[i]=__0[i];
                Rows[key]=new Bound{ Row=__instance,Ids=ids };
            } catch {}
        }
        internal static bool IsBound(HomeBgsListRow row,string id) =>
            row!=null && row.gameObject.activeInHierarchy
            && Rows.TryGetValue(row.GetInstanceID(),out var bound) && bound.Row==row
            && Array.IndexOf(bound.Ids,id)>=0;
    }
}
