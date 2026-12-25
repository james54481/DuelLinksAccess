using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private GameObject _dominationStoryRoot;
        private string _dominationStorySignature;
        private float _dominationStoryPoll;
        private bool _restoreDominationStory;
        private string _dominationStoryFocusKey;
        private static string DominationStoryPath(GameObject go)
        {
            foreach (string key in new[] { "%datapath%", "%sublooppath%" })
            {
                string path = RouletteParam(go, key);
                if (DominationDetailPolicy.StoryEntry(path)) return path;
            }
            return null;
        }
        private static string DominationStorySignature(GameObject root)
            => string.Join("|", root.GetComponentsInChildren<Selectable>(false)
                .Where(button => button != null && DominationStoryPath(button.gameObject) != null)
                .Select(button => button.GetInstanceID() + ":" + button.interactable));

        private void ApplyDominationStory(GameObject root)
        {
            if (root?.name != "Album") return;
            var section = _items.FirstOrDefault(it => DominationDetailPolicy.MainStory(it.Label));
            if (section == null) return;
            if (_dominationStoryRoot != root) _restoreDominationStory = false;
            _dominationStoryRoot = root;
            _dominationStorySignature = DominationStorySignature(root);
            var entries = root.GetComponentsInChildren<Selectable>(false).Where(button => button != null)
                .Select(button => (Button: button, Path: DominationStoryPath(button.gameObject)))
                .Where(entry => entry.Path != null).GroupBy(entry => entry.Path)
                .Select(group => group.OrderByDescending(entry => entry.Button.interactable).First()).ToArray();
            section.RoomKey = "domination:story:main";
            section.Label = Loc.Get(entries.Length > 0 ? "domination_story_expanded" : "domination_story_collapsed");
            int insert = _items.IndexOf(section) + 1;
            int ordinal = 0;
            foreach (var entry in entries)
            {
                ordinal++;
                var item = _items.FirstOrDefault(screenItem => screenItem.Go == entry.Button.gameObject);
                if (item != null && entry.Button.interactable && !DominationDetailPolicy.Secret(item.Label))
                {
                    _items.Remove(item);
                    item.RoomKey = entry.Path;
                    string title = DominationDetailPolicy.RemovePlaybackPrefix(item.Label);
                    if (title.Length != 0) item.Label = Loc.Get("domination_story_play", title);
                    _items.Insert(Math.Min(insert++, _items.Count), item);
                }
                else if (!entry.Button.interactable)
                {
                    if (item != null) _items.Remove(item);
                    _items.Insert(Math.Min(insert++, _items.Count), new ScreenItem { Go = entry.Button.gameObject,
                        RoomKey = entry.Path, Type = ItemType.Information, Label = Loc.Get("domination_story_locked", ordinal) });
                }
            }
            foreach (var item in _items)
            {
                string key = DominationMapPolicy.ButtonKey(item.Go?.name);
                if (key != null) item.Label = Loc.Get(key);
            }
            DebugLogger.Log(LogCategory.Handler, "DominationStory", $"expanded={entries.Length > 0} native chapter rows={entries.Length}");
        }
        private void PollDominationStory()
        {
            if (!_scanned || _dominationStoryRoot == null || _dominationStoryRoot != _screenRoot
                || GameStateTracker.CurrentScreen == GameScreen.Dialog
                || Time.unscaledTime < _dominationStoryPoll) return;
            _dominationStoryPoll = Time.unscaledTime + .25f;
            if (DominationStorySignature(_screenRoot) == _dominationStorySignature || _tabRescanDelay >= 0f) return;
            _dominationStoryFocusKey = _focusIndex >= 0 && _focusIndex < _items.Count ? _items[_focusIndex].RoomKey : null;
            _restoreDominationStory = true;
            _tabRescanDelay = .2f;
        }
        private bool RestoreDominationStory()
        {
            if (!_restoreDominationStory || _dominationStoryRoot != _screenRoot) return false;
            _restoreDominationStory = false;
            int index = _dominationStoryFocusKey != null ? _items.FindIndex(item => item.RoomKey == _dominationStoryFocusKey) : -1;
            if (index < 0) index = _items.FindIndex(item => item.RoomKey == "domination:story:main");
            if (index < 0) return false;
            _focusIndex = index;
            AnnounceCurrentItem();
            return true;
        }
    }
}