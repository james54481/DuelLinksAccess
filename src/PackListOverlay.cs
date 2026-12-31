using System;
using System.Collections.Generic;
using Il2CppYgomGame.Shop;
using Il2CppYgomGame.CardList;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess;

// Only the displayed native PackContent panel. This shortcut never purchases a pack.
internal static class PackListOverlay
{
    private static PackContent _pack;
    private static int _id, _focus;
    private static float _nextPoll;
    private static bool _browsing;
    private static readonly List<int> Cards = new();

    private static bool Visible(Toggle t) => t != null && t.isActiveAndEnabled
        && t.gameObject.activeInHierarchy && t.interactable;
    private static bool Available(PackContent p) => p != null && p.gameObject.activeInHierarchy
        && Visible(p.remainToggle) && Visible(p.possessToggle);
    private static PackListMode Mode(PackContent p)
        => PackListPolicy.Mode(p.remainToggle.isOn, p.possessToggle.isOn);
    private static string ModeLabel(PackListMode mode) => Loc.Get(mode == PackListMode.Remaining
        ? "pack_list_remaining" : mode == PackListMode.Owned ? "pack_list_owned" : "pack_list_mode_unknown");

    private static void Reset()
    {
        _pack = null;
        _id = 0;
        _browsing = false;
        Cards.Clear();
        _focus = 0;
    }
    private static PackContent Find()
    {
        PackContent found = null;
        foreach (var p in Resources.FindObjectsOfTypeAll<PackContent>())
        {
            if (!Available(p)) continue;
            if (found != null) return null;
            found = p;
        }
        return found;
    }
    private static void AddCards(RectTransform container)
    {
        if (container == null || !container.gameObject.activeInHierarchy || _pack.cardItems == null) return;
        // Walk the rendered native card cells in their current hierarchy order.
        foreach (var item in container.GetComponentsInChildren<ShopContentItem>(false))
        {
            if (item == null || !item.gameObject.activeInHierarchy) continue;
            int id = item.Mrk;
            if (id <= 0 || Cards.Contains(id)) continue;
            if (_pack.cardItems.TryGetValue(id, out var bound) && bound != null
                && bound.GetInstanceID() == item.GetInstanceID()) Cards.Add(id);
        }
    }
    private static void Refresh()
    {
        int previous = _focus >= 2 && _focus - 2 < Cards.Count ? Cards[_focus - 2] : 0;
        Cards.Clear();
        AddCards(_pack.urBaseViewContent);
        AddCards(_pack.otherCardsViewContent);
        if (previous > 0 && Cards.Contains(previous)) _focus = Cards.IndexOf(previous) + 2;
        _focus = Math.Clamp(_focus, 0, Cards.Count + 1);
    }
    private static void Announce()
    {
        var mode = Mode(_pack);
        if (_focus < 2)
        {
            var target = _focus == 0 ? PackListMode.Remaining : PackListMode.Owned;
            ScreenReader.Say(Loc.Get(mode == target ? "pack_list_selected" : "pack_list_unselected", ModeLabel(target)));
            return;
        }
        int id = Cards[_focus - 2];
        var name = CardFormatter.GetName(id);
        if (!_pack.cardItems.TryGetValue(id, out var item) || item == null || !item.gameObject.activeInHierarchy)
        {
            ScreenReader.Say(Loc.Get("pack_list_unavailable"));
            return;
        }
        int? count = PackListPolicy.Count(mode, item.remainNum, item.possessNum);
        string amount = !count.HasValue ? Loc.Get("pack_list_count_unknown")
            : Loc.Get(mode == PackListMode.Remaining ? "pack_list_remaining_count" : "pack_list_owned_count", count.Value);
        ScreenReader.Say(Loc.Get("pack_list_card", name, amount, _focus - 1, Cards.Count));
    }
    private static void ChangeMode(PackListMode target)
    {
        var toggle = target == PackListMode.Remaining ? _pack.remainToggle : _pack.possessToggle;
        // Unity Toggle invokes the same native callback as a mouse click.
        if (Visible(toggle) && !toggle.isOn) toggle.isOn = true;
        _focus = target == PackListMode.Remaining ? 0 : 1;
        Refresh();
        Announce();
        MelonLogger.Msg($"[PackListAccess] mode={Mode(_pack)} cards={Cards.Count} pack={_pack.packID}");
    }

    internal static bool Update()
    {
        try
        {
            if (GameStateTracker.CurrentScreen == GameScreen.Duel
                || GameStateTracker.CurrentScreen == GameScreen.Deck
                || GameStateTracker.CurrentScreen == GameScreen.CardDetail
                || GameStateTracker.CurrentScreen == GameScreen.Dialog)
            {
                Reset();
                return false;
            }
            if (!Available(_pack))
            {
                if (_id != 0) Reset();
                if (Time.unscaledTime < _nextPoll) return false;
                _nextPoll = Time.unscaledTime + .5f;
                _pack = Find();
                if (_pack == null) return false;
            }
            if (_id != _pack.GetInstanceID())
            {
                _id = _pack.GetInstanceID();
                _browsing = false;
                ScreenReader.Say(Loc.Get("pack_list_hint"));
                MelonLogger.Msg($"[PackListAccess] native panel pack={_pack.packID} mode={Mode(_pack)}");
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.L))
            {
                _browsing = !_browsing;
                if (!_browsing) { ScreenReader.Say(Loc.Get("pack_list_exit")); return true; }
                _focus = Mode(_pack) == PackListMode.Owned ? 1 : 0;
                Refresh();
                ScreenReader.Say(Loc.Get("pack_list_intro", ModeLabel(Mode(_pack)), Cards.Count));
                return true;
            }
            if (!_browsing) return false;
            if (InputManager.TryConsumeKeyDown(KeyCode.Escape) || InputManager.TryConsumeKeyDown(KeyCode.Backspace))
            {
                _browsing = false;
                ScreenReader.Say(Loc.Get("pack_list_exit"));
                return true;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Tab))
            {
                ChangeMode(Mode(_pack) == PackListMode.Owned ? PackListMode.Remaining : PackListMode.Owned);
                return true;
            }
            bool prev = InputManager.TryConsumeKeyDownOrRepeat(KeyCode.LeftArrow) || InputManager.TryConsumeKeyDownOrRepeat(KeyCode.UpArrow);
            bool next = InputManager.TryConsumeKeyDownOrRepeat(KeyCode.RightArrow) || InputManager.TryConsumeKeyDownOrRepeat(KeyCode.DownArrow);
            if (prev || next)
            {
                Refresh();
                _focus = Math.Clamp(_focus + (prev ? -1 : 1), 0, Cards.Count + 1);
                Announce();
            }
            else if (InputManager.TryConsumeKeyDown(KeyCode.Home)) { Refresh(); _focus = 0; Announce(); }
            else if (InputManager.TryConsumeKeyDown(KeyCode.End)) { Refresh(); _focus = Cards.Count + 1; Announce(); }
            else if (InputManager.TryConsumeKeyDown(KeyCode.Return) || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter))
            {
                if (_focus < 2) ChangeMode(_focus == 0 ? PackListMode.Remaining : PackListMode.Owned);
                else Announce(); // intentionally no purchase or hidden card action
            }
            else if (InputManager.TryConsumeKeyDown(KeyCode.V) || InputManager.TryConsumeKeyDown(KeyCode.I)
                || InputManager.TryConsumeKeyDown(KeyCode.Space)) { Refresh(); Announce(); }
            return true;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("[PackListAccess] " + ex.Message);
            Reset();
            _nextPoll = Time.unscaledTime + 2f;
            return false;
        }
    }
}