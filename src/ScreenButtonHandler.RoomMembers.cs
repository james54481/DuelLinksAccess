using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppYgomSystem.Htjson;
using Il2CppYgomSystem.Utility;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private static IEnumerable<string> RoomMemberPaths(HtjsonNode node)
        {
            if (node == null || node.replaceParam == null) yield break;
            foreach (var key in new[] { "%sublooppath%", "%datapath%", "%basepath%" })
                if (node.replaceParam.TryGetValue(key, out var value) && value != null)
                    yield return value.ToString();
        }

        private static (int? wins, int? losses) ReadRoomMemberCounts(GameObject go, GameObject root, string name)
        {
            // Keep all reads in the member's own row, never cross into a second member.
            for (Transform row = go.transform; row != null && row.gameObject != root; row = row.parent)
            {
                if (row.GetComponentsInChildren<Selectable>(false).Count(x => x.gameObject.name == "duelist") > 1
                    || row.GetComponent<ScrollRect>() != null) break;
                var visible = row.GetComponentsInChildren<Text>(false).Select(RoomText)
                    .Where(x => x.Length > 0 && x != name).ToArray();
                var numbers = DuelRoomMainPolicy.MemberCounts(visible);
                if (numbers.wins.HasValue && numbers.losses.HasValue) return numbers;
                foreach (var node in row.GetComponentsInChildren<HtjsonNode>(false))
                foreach (string path in RoomMemberPaths(node))
                {
                    string data = DuelRoomMainPolicy.MemberRowPath(path);
                    if (data.Length == 0) continue;
                    string Read(string key) => LabelExtractor.StripRichText(
                        ClientWork.getStringByJsonPath(data + "." + key, "") ?? "").Trim();
                    if (!new[] { "name", "player.name", "duelist.name", "duelist_name", "player_name" }
                        .Any(key => Read(key) == name)) continue;
                    int? ReadCount(params string[] keys)
                    {
                        foreach (string key in keys)
                        {
                            int value = ClientWork.getIntByJsonPath(data + "." + key, -1);
                            if (value >= 0) return value;
                            if (DuelRoomMainPolicy.Count(Read(key), out value)) return value;
                        }
                        return null;
                    }
                    int? wins = numbers.wins ?? ReadCount("win", "wins", "win_count", "winCount");
                    int? losses = numbers.losses ?? ReadCount("lose", "loss", "losses", "lose_count", "loss_count", "loseCount", "lossCount");
                    if (wins.HasValue && losses.HasValue) return (wins, losses);
                }
            }
            return (null, null);
        }

        private void ApplyRoomMembers(GameObject root)
        {
            var choices = _items.Where(item => item.Go != null && item.Go.name == "btn"
                && item.Go.GetComponent<Selectable>() != null && DuelRoomMainPolicy.MemberCategory(item.Label)).ToArray();
            var members = _items.Where(item => item.Go != null && item.Go.name == "duelist").ToArray();
            if (choices.Length == 0 || choices.Select(item => item.Label).Distinct().Count() != choices.Length) return;

            // Native member screens expose the active category through the scrollbar's
            // category data; the other category is a real, clickable button.
            var selectedSources = _items.Where(item => item.Go != null && item.Go.GetComponent<Scrollbar>() != null
                && DuelRoomMainPolicy.MemberCategory(item.Label)).ToArray();
            string selected = selectedSources.Length == 1 ? selectedSources[0].Label : null;
            if (selected == null && members.Length > 0)
            {
                var activeTitles = new HashSet<string>(StringComparer.Ordinal);
                foreach (var bar in root.GetComponentsInChildren<Scrollbar>(false))
                {
                    if (bar == null) continue;
                    for (var current = bar.transform; current != null && current.gameObject != root; current = current.parent)
                    foreach (string path in RoomMemberPaths(current.GetComponent<HtjsonNode>()))
                    {
                        if (!DuelRoomMainPolicy.MemberRecordPath(path)) continue;
                        string title = ClientWork.getStringByJsonPath(path + ".title", "");
                        if (DuelRoomMainPolicy.MemberCategory(title)) activeTitles.Add(title);
                    }
                }
                if (activeTitles.Count == 1) selected = activeTitles.First();
            }
            if (choices.Length == 1 && choices[0].Label == selected) selected = null;
            foreach (var item in choices)
            {
                var go = item.Go;
                string title = item.Label, key = "membercategory:" + title;
                item.RoomKey = key;
                if (selected != null)
                    item.Label = Loc.Get(selected == title ? "deck_auto_selected" : "deck_auto_not_selected", title);
                item.NativeAction = () =>
                {
                    if (root != _screenRoot || !LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return;
                    if (selected == title) { ScreenReader.Say(item.Label); return; }
                    _roomMainRestoreKey = key;
                    if (!ClickRoomSearch(root, go))
                    {
                        _roomMainRestoreKey = null;
                        ScreenReader.Say(Loc.Get("screen_click_error"));
                        return;
                    }
                    _tabRescanDelay = 0.3f;
                };
            }
            if (selected != null && choices.Length == 1)
            {
                string label = Loc.Get("deck_auto_selected", selected);
                _items.Add(new ScreenItem { Go = choices[0].Go, Type = ItemType.Information, Label = label,
                    RoomKey = "membercategory:" + selected });
            }

            foreach (var item in members)
            {
                var go = item.Go;
                string Label()
                {
                    if (!LabelExtractor.IsAlive(go) || !go.activeInHierarchy) return item.Label;
                    string name = LabelExtractor.GetLabel(go);
                    if (string.IsNullOrWhiteSpace(name)) return item.Label;
                    var counts = ReadRoomMemberCounts(go, root, name);
                    return counts.wins.HasValue && counts.losses.HasValue
                        ? Loc.Get("room_member_record", name, counts.wins.Value, counts.losses.Value) : name;
                }
                item.RoomKey = "roommember:" + go.GetInstanceID();
                item.LiveLabel = Label;
                item.Label = Label();
            }
        }
    }
}
