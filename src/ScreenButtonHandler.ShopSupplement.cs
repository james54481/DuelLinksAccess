using System;
using System.Linq;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;

namespace DuelLinksAccess {
    public partial class ScreenButtonHandler {
        private static bool TrySupplementRow(GameObject go, string group, out string path, out string category) {
            path = category = null;
            if (go == null || !go.activeInHierarchy || go.transform.parent?.name != "dispTop") return false;
            var binding = go.GetComponent<HtjsonNode>()?.replaceParam;
            if (binding == null || !binding.TryGetValue("%datapath%", out var value)) return false;
            path = value?.ToString();
            category = ShopLineupPolicy.SupplementCategory(path, group);
            return category != null && path.EndsWith("." + go.name, StringComparison.Ordinal);
        }

        private void AddShopSupplementRows(GameObject root, string group, Dictionary<string,string> names,
            Il2CppSystem.Collections.Generic.Dictionary<string,Il2CppSystem.Object>[] catalogs) {
            if (group != "sp" && group != "item") return;
            var seen = new HashSet<string>();
            foreach (var node in root.GetComponentsInChildren<HtjsonNode>(false)) {
                var target = node?.gameObject;
                if (!TrySupplementRow(target,group,out string path,out string category) || !seen.Add(path)) continue;
                string link = ClientWork.getStringByJsonPath(path+".link","");
                string categoryPath = path.Substring(0,path.IndexOf(".data.now.list.",StringComparison.Ordinal));
                string categoryName = LabelExtractor.StripRichText(ClientWork.getStringByJsonPath(categoryPath+".title","")).Trim();
                if (string.IsNullOrWhiteSpace(categoryName)) continue;
                var info = _items.FirstOrDefault(i=>i.ShopFocusKey=="info:"+path);
                string name = ReadShopBoxName(path,link,names,catalogs);
                // Native product heading/summary is useful even if a later box has no verified title.
                string label = ShopLineupPolicy.AddBoxName(categoryName,name);
                if (category=="deckbuild" && name==null && info!=null && !string.IsNullOrWhiteSpace(info.Label))
                    label += "，" + info.Label;
                if (_items.Any(i=>i.ShopFocusKey=="open:"+path)) continue;
                var entry = new ScreenItem { Go=target, ShopFocusKey="open:"+path, Label=label, Type=ItemType.Information };
                if (ShopLineupPolicy.SupplementProductRoute(category,link)) {
                    entry.Type=ItemType.Button;
                    entry.Label=Loc.Get("shop_lineup_open",label);
                    entry.NativeAction=()=>{
                        if (_screenRoot!=root || !LabelExtractor.IsAlive(target)
                            || !TrySupplementRow(target,group,out string current,out string currentCategory)
                            || current!=path || currentCategory!=category
                            || ClientWork.getStringByJsonPath(path+".link","")!=link
                            || !ShopLineupPolicy.SupplementProductRoute(category,link)) return;
                        UrlScheme.Open(link,null,null,target);
                        MelonLogger.Msg("[ShopSupplement] opened native product view: "+category);
                    };
                } else if (category=="bundle") {
                    // Do not synthesize or dispatch unverified purchase, webapi or external URLs.
                    // Use only a unique real native banner control, if the row provides one.
                    var controls = target.GetComponentsInChildren<Selectable>(false).Where(b=>b!=null
                        && b.gameObject.name=="vl" && b.gameObject.activeInHierarchy && b.IsInteractable()
                        && ExecuteEvents.GetEventHandler<IPointerClickHandler>(b.gameObject)==b.gameObject).ToArray();
                    if (controls.Length==1) {
                        var control=controls[0];
                        entry.Type=ItemType.Button; entry.Label=Loc.Get("shop_lineup_open",label);
                        entry.NativeAction=()=>{
                            if (_screenRoot!=root || !LabelExtractor.IsAlive(target)
                                || !TrySupplementRow(target,group,out string current,out string currentCategory)
                                || current!=path || currentCategory!=category || ClientWork.getStringByJsonPath(path+".link","")!=link
                                || control==null || !control.gameObject.activeInHierarchy || !control.IsInteractable()
                                || !control.transform.IsChildOf(target.transform)
                                || ExecuteEvents.GetEventHandler<IPointerClickHandler>(control.gameObject)!=control.gameObject) return;
                            var evt=new PointerEventData(EventSystem.current);
                            ExecuteEvents.Execute(control.gameObject,evt,ExecuteEvents.pointerDownHandler);
                            ExecuteEvents.Execute(control.gameObject,evt,ExecuteEvents.pointerUpHandler);
                            ExecuteEvents.Execute(control.gameObject,evt,ExecuteEvents.pointerClickHandler);
                        };
                    }
                    if (Main.DebugMode) MelonLogger.Msg("[ShopSupplement] bundle banner controls="+controls.Length+
                        " routeScheme="+(link.Contains("://") ? link.Substring(0,link.IndexOf("://",StringComparison.Ordinal)) : "unknown"));
                }
                // Preserve existing intro control separately, and put product before its intro.
                int at=info==null ? _items.FindIndex(i=>i.Go!=null && i.Go.name=="FooterButton0") : _items.IndexOf(info);
                if (at<0) at=_items.FindIndex(i=>i.Go!=null && i.Go.name=="BackButton");
                if (at<0) at=_items.Count;
                _items.Insert(at,entry);
                MelonLogger.Msg("[ShopSupplement] "+category+" row="+target.name+" actionable="+(entry.Type==ItemType.Button));
            }
        }
    }
}
