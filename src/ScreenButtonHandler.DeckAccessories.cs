using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomGame.Menu;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static int CenteredDeckAccessory(CustomizeViewController vc, bool sleeve,
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<CustomizeViewController.ListItem> items)
        {
            var scroll = sleeve ? vc.sleeveScroll : vc.matScroll;
            var snap = sleeve ? vc.sleeveScrollSnap : vc.matScrollSnap;
            var viewport = scroll?.viewport ?? scroll?.transform.TryCast<RectTransform>();
            if (viewport == null || snap == null || snap.isDragging || snap.isTweening) return -1;
            var canvas = viewport.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            float X(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(camera,
                rect.TransformPoint(rect.rect.center)).x;
            float target = X(viewport);
            int closest = -1;
            float best = float.MaxValue, second = float.MaxValue;
            for (int i = 0; i < items.Length; i++)
            {
                var rect = items[i]?.rectTransform;
                if (rect == null || !rect.gameObject.activeInHierarchy) continue;
                float distance = Mathf.Abs(X(rect) - target);
                if (distance < best) { second = best; best = distance; closest = i; }
                else if (distance < second) second = distance;
            }
            // Only accept a distinct, centered item; never pick a neighbor
            // during a transition or mistake the saved marker for the preview.
            return best <= 12f && second - best >= 5f ? closest : -1;
        }

        private static string CurrentDeckAccessory(CustomizeViewController vc, bool sleeve)
        {
            try
            {
                var marker = sleeve ? vc.sleeveSelect : vc.matSelect;
                var items = sleeve ? vc.sleeveItems : vc.matItems;
                var ids = sleeve ? vc.sleeveList : vc.matList;
                var snap = sleeve ? vc.sleeveScrollSnap : vc.matScrollSnap;
                if (items == null || ids == null || ids.Length == 0 || items.Length != ids.Length)
                    return Loc.Get("deck_accessory_current_unknown");
                bool markerActive = marker != null && marker.activeInHierarchy;
                bool dirty = vc.footerButton?.IsInteractable() == true;

                var direct = new List<int>();
                for (int i = 0; i < items.Length; i++)
                {
                    var rect = items[i]?.rectTransform;
                    if (markerActive && rect != null && rect.gameObject.activeInHierarchy
                        && (marker.transform == rect || marker.transform.IsChildOf(rect))) direct.Add(i);
                }
                int index;
                if (direct.Count > 0)
                {
                    index = DeckAccessoryPolicy.MarkedIndex(ids.Length, direct, -1, -1);
                }
                else if (markerActive && !dirty)
                {
                    // Some layouts draw the selection arrow separately. Match
                    // its horizontal center to one item and require it to agree
                    // with the stopped native carousel before reading a name.
                    if (snap == null || snap.isDragging || snap.isTweening
                        || marker.transform.TryCast<RectTransform>() is not RectTransform mt)
                        return Loc.Get("deck_accessory_current_unknown");
                    var canvas = marker.GetComponentInParent<Canvas>();
                    var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                        ? canvas.worldCamera : null;
                    Vector2 Position(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(
                        camera, rect.TransformPoint(rect.rect.center));
                    float x = Position(mt).x;
                    int closest = -1;
                    float best = float.MaxValue, second = float.MaxValue;
                    for (int i = 0; i < items.Length; i++)
                    {
                        var rect = items[i]?.rectTransform;
                        if (rect == null || !rect.gameObject.activeInHierarchy) continue;
                        float distance = Mathf.Abs(Position(rect).x - x);
                        if (distance < best) { second = best; best = distance; closest = i; }
                        else if (distance < second) second = distance;
                    }
                    if (best > 12f || second - best < 5f) closest = -1;
                    index = DeckAccessoryPolicy.MarkedIndex(ids.Length, direct, closest, snap.hPage);
                }
                else index = -1;
                int preview = dirty ? CenteredDeckAccessory(vc, sleeve, items) : -1;
                index = DeckAccessoryPolicy.ChooseReportedIndex(ids.Length, index, preview, dirty, out bool pending, out bool previewOnly);
                if (index < 0 || ids[index] <= 0) return Loc.Get("deck_accessory_current_unknown");
                string id = ids[index].ToString();
                string name = DialogHandler.DeckAccessoryName(sleeve, id);
                if (name == Loc.Get(sleeve ? "accessory_sleeve" : "accessory_mat", id))
                    return Loc.Get("deck_accessory_current_unknown");
                name = DeckAccessoryPolicy.WithoutCategory(name, sleeve);
                return previewOnly ? Loc.Get("deck_accessory_preview_only", name)
                    : pending ? Loc.Get("deck_accessory_pending_name", name) : name;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "DeckAccessories", $"Selected label: {ex.Message}");
                return Loc.Get("deck_accessory_current_unknown");
            }
        }

        private void ApplyDeckAccessoryScreen()
        {
            if (_screenRoot?.name != "Customize") return;
            var vc = _screenRoot.GetComponent<CustomizeViewController>();
            if (vc == null) return;
            var lists = _items.Where(it => it.Go != null && it.Go.name == "Collection"
                && it.Go.transform.IsChildOf(_screenRoot.transform)).ToArray();
            if (lists.Length == 2 && vc.sleeveScroll != null && vc.matScroll != null)
            {
                // The two controls sit immediately after their corresponding
                // native carousels. Only collapse that observed layout.
                int sleeve = _items.FindIndex(it => it.Go != null && it.Go.name == "SleeveBase(Clone)"
                    && it.Go.transform.IsChildOf(vc.sleeveScroll.transform));
                int mat = _items.FindIndex(it => it.Go != null && it.Go.name == "MatBase(Clone)"
                    && it.Go.transform.IsChildOf(vc.matScroll.transform));
                if (sleeve >= 0 && sleeve < _items.IndexOf(lists[0])
                    && _items.IndexOf(lists[0]) < mat && mat < _items.IndexOf(lists[1]))
                {
                    lists[0].LiveLabel = () => Loc.Get("deck_accessory_sleeve_list",
                        CurrentDeckAccessory(vc, true));
                    lists[1].LiveLabel = () => Loc.Get("deck_accessory_mat_list",
                        CurrentDeckAccessory(vc, false));
                    foreach (var list in lists) list.Label = list.LiveLabel();
                    _items.RemoveAll(it => it.Go != null
                        && (it.Go.name == "SleeveBase(Clone)" || it.Go.name == "MatBase(Clone)"
                            || it.Go.GetComponentInParent<Scrollbar>() != null));
                }
            }
            foreach (var item in _items)
            {
                if (item.Go == null) continue;
                if (vc.footerButton != null && item.Go == vc.footerButton.gameObject)
                    item.Label = Loc.Get("deck_accessory_save");
                else if (item.Go.name == "BackButton") item.Label = Loc.Get("screen_back");
                else if (item.Go.name == "HomeButton") item.Label = Loc.Get("deck_view_home");
            }
        }
    }
}
