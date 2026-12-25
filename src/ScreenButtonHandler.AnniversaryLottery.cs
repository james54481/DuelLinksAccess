using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Il2CppYgomSystem.Utility;
namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private void ApplyAnniversaryLottery(GameObject root)
        {
            if (root == null || root.name != "HtjsonPage") return;
            var matched = _items.Where(i => i.Go != null && i.Go.activeInHierarchy)
                .Select(i => (Item: i, Row: RouletteParam(i.Go, "%sublooppath%"),
                    Index: AnniversaryLotteryPolicy.RewardIndex(RouletteParam(i.Go, "%basepath%"), i.Go.name,
                        RouletteParam(i.Go, "%sublooppath%"))))
                .Where(x => x.Index.HasValue).OrderBy(x => x.Index.Value).ToArray();
            // Only the confirmed Campaign148 lottery owns this path.
            // Never scan arbitrary text, or alter the draw controls' availability.
            if (matched.Length == 0) return;
            foreach (var item in _items)
                if (AnniversaryLotteryPolicy.IsBackLabel(true, item.Label))
                    item.Label = Loc.Get("screen_back");
            foreach (var row in matched)
            {
                string native = AnniversaryLotteryPolicy.NativeReward(
                    ClientWork.getStringByJsonPath(row.Row + ".balloon", ""));
                if (native != null)
                    row.Item.Label = Loc.Get("anniversary_lottery_reward", native);
            }
            var rewards = matched.Select(x => x.Item).ToArray();
            int start = _items.FindIndex(i => rewards.Contains(i));
            _items.RemoveAll(i => rewards.Contains(i));
            _items.InsertRange(start, rewards);
            _items.RemoveAll(i => i.Go != null && i.Go.GetComponent<Scrollbar>() != null
                && RouletteParam(i.Go, "%basepath%") == AnniversaryLotteryPolicy.Page);
            DebugLogger.Log(LogCategory.Handler, "AnniversaryLottery",
                "Native reward entries: " + string.Join(" | ", matched.Select(x => x.Item.Label)));
        }
    }
}
