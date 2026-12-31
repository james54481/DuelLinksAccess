using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Menu;
using Il2CppYgomGame.Utility;
using MelonLoader;

namespace DuelLinksAccess {
    public partial class ShopHandler {
        private sealed class CosmeticEntry {
            internal string Key,Label;
            internal Action Action;
        }
        private GameObject _cosmeticRoot;
        private readonly List<CosmeticEntry> _cosmetics=new();
        private int _cosmeticIndex;
        private float _cosmeticRefreshAt;
        private readonly HashSet<string> _cosmeticTrace=new();
        private void ResetCosmeticShop() {
            _cosmeticRoot=null; _cosmetics.Clear(); _cosmeticIndex=0; _cosmeticRefreshAt=0;
        }
        private bool UpdateCosmeticShop() {
            var acc=_vc?.accsMerchView;
            var home=_vc?.homeBgMerchView;
            bool a=IsMerchViewActive(acc),h=IsMerchViewActive(home);
            if (a==h) {
                if (_cosmeticRoot!=null) {ResetCosmeticShop(); _initialScanDone=false; _initialScanDelay=.2f;}
                return false;
            }
            GameObject root=a?acc.gameObject:home.gameObject;
            bool changed=_cosmeticRoot!=root;
            if (changed) {
                ResetCosmeticShop(); _cosmeticRoot=root; _currentCategory=a?Category.Accessories:Category.HomeBg;
                _initialScanDone=true; _purchaseActionMode=false;
            }
            bool oldEmpty=_cosmetics.Count==0;
            if (changed || Time.unscaledTime>=_cosmeticRefreshAt) {
                _cosmeticRefreshAt=Time.unscaledTime+.45f;
                RefreshCosmeticEntries(acc,home,a);
                if (changed || (oldEmpty && _cosmetics.Count>0)) SayCosmetic(true);
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Escape)||InputManager.TryConsumeKeyDown(KeyCode.Backspace)) {
                GoBack(); return true;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.G)) {ScreenReader.Say(ReadAllBalances());return true;}
            if (InputManager.TryConsumeKeyDown(KeyCode.Space)) {RefreshCosmeticEntries(acc,home,a);SayCosmetic(true);return true;}
            if (InputManager.TryConsumeKeyDown(KeyCode.V)||InputManager.TryConsumeKeyDown(KeyCode.I)||InputManager.TryConsumeKeyDown(KeyCode.B)) {SayCosmetic();return true;}
            int delta=0;
            if (InputManager.TryConsumeKeyDown(KeyCode.RightArrow)||InputManager.TryConsumeKeyDown(KeyCode.DownArrow)) delta=1;
            else if (InputManager.TryConsumeKeyDown(KeyCode.LeftArrow)||InputManager.TryConsumeKeyDown(KeyCode.UpArrow)) delta=-1;
            else if (InputManager.TryConsumeKeyDown(KeyCode.Tab)) delta=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?-1:1;
            if (delta!=0) {
                RefreshCosmeticEntries(acc,home,a);
                _cosmeticIndex=Math.Max(0,Math.Min(_cosmetics.Count-1,_cosmeticIndex+delta));
                SayCosmetic();return true;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Home)||InputManager.TryConsumeKeyDown(KeyCode.End)) {
                _cosmeticIndex=Input.GetKey(KeyCode.End)?Math.Max(0,_cosmetics.Count-1):0; SayCosmetic(); return true;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Return)||InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter)) {
                if (_operationCooldown>0f||_cosmeticIndex<0||_cosmeticIndex>=_cosmetics.Count) return true;
                string previous=_cosmetics[_cosmeticIndex].Key;
                RefreshCosmeticEntries(acc,home,a);
                if (_cosmetics.Count==0||_cosmetics[_cosmeticIndex].Key!=previous) {SayCosmetic();return true;}
                var entry=_cosmetics[_cosmeticIndex];
                if (entry.Action==null) {SayCosmetic();return true;}
                _operationCooldown=.4f;
                try {entry.Action();} catch(Exception e) {MelonLogger.Warning("[ShopCosmetic] "+e.Message);ScreenReader.Say(Loc.Get("ui_action_unavailable"));}
                _cosmeticRefreshAt=0;return true;
            }
            return true;
        }
        private void SayCosmetic(bool intro=false) {
            if (_cosmetics.Count==0) {ScreenReader.Say(Loc.Get("shop_no_items")); return;}
            _cosmeticIndex=Math.Max(0,Math.Min(_cosmeticIndex,_cosmetics.Count-1));
            string message=Loc.Get("shop_item_position",_cosmeticIndex+1,_cosmetics.Count,_cosmetics[_cosmeticIndex].Label);
            if (intro) message=Loc.Get("shop_cosmetic_help",GetCategoryName(_currentCategory))+"。"+message;
            ScreenReader.Say(message);
        }
        private void RefreshCosmeticEntries(AccessoriesMerchView acc,HomeBackgroundMerchView home,bool accessory) {
            string old=_cosmeticIndex>=0&&_cosmeticIndex<_cosmetics.Count?_cosmetics[_cosmeticIndex].Key:null;
            var list=new List<CosmeticEntry>();
            try {
                if (accessory) ReadAccessoryEntries(acc,list);
                else ReadBackgroundEntries(home,list);
                list.Add(new CosmeticEntry{Key="back",Label=Loc.Get("screen_back"),Action=GoBack});
                _cosmetics.Clear();_cosmetics.AddRange(list);
                int found=old==null?-1:_cosmetics.FindIndex(i=>i.Key==old);
                _cosmeticIndex=found>=0?found:Math.Max(0,Math.Min(_cosmetics.Count-1,_cosmeticIndex));
            } catch(Exception e) {if(_cosmeticTrace.Add(e.Message)) MelonLogger.Warning("[ShopCosmetic] "+e.Message);}
        }
        private string PriceText(int gem,int crystal) {
            var prices=new List<string>();
            if (gem>0) prices.Add(gem+" "+Loc.Get("shop_gems"));
            if (crystal>0) prices.Add(crystal+" "+Loc.Get("shop_crystals"));
            return string.Join(" / ",prices);
        }
        private static bool SameKey(Il2CppSystem.Collections.Generic.List<string> keys,int i,string key) =>
            keys!=null&&i>=0&&i<keys.Count&&keys[i]==key;
        private void ReadAccessoryEntries(AccessoriesMerchView ac,List<CosmeticEntry> list) {
            if (ac==null||ac.gameObject!=_cosmeticRoot||!ac.gameObject.activeInHierarchy) return;
            foreach (int kind in new[]{AccessoriesMerchView.SleeveItem,AccessoriesMerchView.MatItem}) {
                bool sleeve=kind==AccessoriesMerchView.SleeveItem;
                var sets=ac.itemKeys;
                if (sets==null||kind<0||kind>=sets.Length||sets[kind]==null) continue;
                var keys=sets[kind];
                var current=ac.itemIdx;
                int selected=current!=null&&kind<current.Length?current[kind]:-1;
                string category=Loc.Get(sleeve?"shop_cosmetic_sleeve_list":"shop_cosmetic_mat_list");
                list.Add(new CosmeticEntry{Key="list:"+kind,Label=category,Action=()=>{
                    if (_cosmeticRoot!=ac.gameObject||!ac.gameObject.activeInHierarchy) return;
                    if (sleeve) ac.OnSleevesView();else ac.OnMatsView();
                }});
                for(int i=0;i<keys.Count;i++) {
                    string key=keys[i];if(string.IsNullOrWhiteSpace(key))continue;
                    int imageId=ac.GetItemImageID(kind,key);
                    string name=imageId>0?DialogHandler.DeckAccessoryName(sleeve,imageId.ToString()):Loc.Get("shop_unknown_item");
                    string label=name+"，"+Loc.Get(sleeve?"shop_cosmetic_sleeve":"shop_cosmetic_mat");
                    string price=PriceText(ac.GetItemGemPrice(kind,key),ac.GetItemCrystalPrice(kind,key));
                    if (!string.IsNullOrEmpty(price)) label+="，"+price;
                    if(selected==i) label+="，"+Loc.Get("settings_selected");
                    int ix=i;string stable=key;int image=imageId;
                    list.Add(new CosmeticEntry{Key="accessory:"+kind+":"+key,Label=label,Action=image>0?()=>{
                        if(_cosmeticRoot!=ac.gameObject||!ac.gameObject.activeInHierarchy
                            ||ac.itemKeys==null||kind>=ac.itemKeys.Length||!SameKey(ac.itemKeys[kind],ix,stable)
                            ||ac.GetItemImageID(kind,stable)!=image)return;
                        ac.OnClickItem(kind,image);
                        MelonLogger.Msg("[ShopCosmetic] selected accessory kind="+kind+" image="+image);
                    }:null});
                    TraceCosmetic("accessory",kind,key,imageId,name,price);
                }
            }
            list.Add(new CosmeticEntry{Key="notes",Label=Loc.Get("shop_cosmetic_notes"),Action=()=>{
                if(_cosmeticRoot==ac.gameObject&&ac.gameObject.activeInHierarchy)ac.OnNotesButton();
            }});
        }
        private static string HomeName(int imageId) {
            if(imageId>0) {
                try {if(ItemUtil.GetCategory(imageId).ToString()=="HOME"){
                    string name=ShopSearchPolicy.NativeProductTitle(LabelExtractor.StripRichText(ItemUtil.GetName(imageId)),Loc.Get("shop_item_loading"),Loc.Get("shop_unknown_item"));
                    if(name!=null)return name;
                }}catch{}
            }
            return Loc.Get("shop_cosmetic_bg_id",imageId);
        }
        private void ReadBackgroundEntries(HomeBackgroundMerchView hb,List<CosmeticEntry> list) {
            if(hb==null||hb.gameObject!=_cosmeticRoot||!hb.gameObject.activeInHierarchy)return;
            var tabs=hb.tabButtons;
            if(tabs!=null) for(int i=0;i<tabs.Length;i++) {
                var tab=tabs[i];
                if(tab==null||!tab.gameObject.activeInHierarchy)continue;
                var label=AccessibleUiText.Read(tab.gameObject);
                if(string.IsNullOrWhiteSpace(label))continue;
                int ix=i;
                list.Add(new CosmeticEntry{Key="filter:"+i,Label=label,Action=()=>{
                    if(_cosmeticRoot!=hb.gameObject||!hb.gameObject.activeInHierarchy||hb.tabButtons==null
                        ||ix>=hb.tabButtons.Length||hb.tabButtons[ix]!=tab||!tab.gameObject.activeInHierarchy||!tab.IsInteractable())return;
                    tab.onClick.Invoke();
                }});
            }
            var keys=hb.itemList;
            if(keys==null||keys.Count==0) {
                string raw=ActiveRowText(hb.emptyText,hb.gameObject);
                if(!string.IsNullOrWhiteSpace(raw)) list.Add(new CosmeticEntry{Key="empty",Label=raw});
            }else for(int i=0;i<keys.Count;i++) {
                string key=keys[i];if(string.IsNullOrWhiteSpace(key))continue;
                int kind=HomeBackgroundMerchView.HomeBgItem;
                int image=hb.GetItemImageID(kind,key);
                string name=HomeName(image);
                string label=name;
                string price=PriceText(hb.GetItemGemPrice(kind,key),hb.GetItemCrystalPrice(kind,key));
                if(!string.IsNullOrWhiteSpace(price))label+="，"+price;
                if(hb.curHomeBgId==key) label+="，"+Loc.Get("settings_selected");
                int ix=i;string stable=key;
                list.Add(new CosmeticEntry{Key="background:"+key,Label=label,Action=()=>{
                    if(_cosmeticRoot!=hb.gameObject||!hb.gameObject.activeInHierarchy||!SameKey(hb.itemList,ix,stable))return;
                    var rows=hb.rowList;
                    if(rows==null){ScreenReader.Say(Loc.Get("ui_action_unavailable"));return;}
                    var matches=new List<Il2CppYgomGame.Customize.HomeBgsListRow>(); foreach(var row in rows) if(ShopHomeRowBindings.IsBound(row,stable)) matches.Add(row);
                    if(matches.Count!=1){ScreenReader.Say(Loc.Get("ui_action_unavailable"));return;}
                    hb.OnClickHomeBg(stable,matches[0]);
                    MelonLogger.Msg("[ShopCosmetic] selected background item="+stable);
                }});
                TraceCosmetic("background",kind,key,image,name,price);
            }
            list.Add(new CosmeticEntry{Key="notes",Label=Loc.Get("shop_cosmetic_notes"),Action=()=>{
                if(_cosmeticRoot==hb.gameObject&&hb.gameObject.activeInHierarchy)hb.OnNotesButton();
            }});
        }
        private void TraceCosmetic(string kind,int group,string key,int image,string name,string price) {
            string log=$"{kind} group={group} key={key} image={image} title={name} price={price}";
            if(_cosmeticTrace.Add(log))MelonLogger.Msg("[ShopCosmetic] "+log);
        }
    }
}
