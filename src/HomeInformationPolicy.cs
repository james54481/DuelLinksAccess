namespace DuelLinksAccess
{
    public static class HomeInformationPolicy
    {
        public static string RowPath(string path) => path != null
            && System.Text.RegularExpressions.Regex.IsMatch(path,
                @"^Information\.page\.[A-Za-z0-9_]+(?:\.[A-Za-z0-9_]+)*\.list[0-9]*\.[0-9]+$") ? path : null;
        public static bool BlockNativeBack(bool requested, bool closing, bool atHome, bool dialogOpen)
            => (requested || closing) && atHome && !dialogOpen;
        public static string BannerKey(string path)
        {
            // james54481, 2026-12-04: verified against the native activity
            // pages. Shared GUI_T_Banner filenames must not name other events.
            if (path == "file://Event/Ev0159/Images/#/GUI_T_Banner")
                return "home_information_goha_rush_festival";
            if (path == "file://Event/Ev0059/Images/#/GUI_T_Banner")
                return "home_information_tour_guide_bingo";
            if (path == "file://Event/Ev0202/Images/#/GUI_T_Banner")
                return "home_information_lukeman_event";
            // Event images reuse GUI_T_Banner2; identify this one by its full
            // event path, never by that shared filename alone.
            if (path != null && path.EndsWith("/Event/Ev0196/Images/#/GUI_T_Banner2", System.StringComparison.Ordinal))
                return "home_information_duelist_road_lottery";
            // 2026-12-23: each exact native banner path verified in the ongoing activity list.
            if (path == "file://Event/Ev0203/Images/#/GUI_T_Banner")
                return "home_information_rafael_unlock";
            if (path == "file://Special/Images/#/Campaign146_Banner1")
                return "home_information_anniversary_eve";
            if (path == "file://Special/Images/#/Campaign148_Banner2")
                return "home_information_anniversary_lucky_draw";
            if (path == "file://Special/Images/#/Campaign22_Banner1")
                return "home_information_pick_a_gift";
            if (path == "file://Temp/Event/Ev0194/Images/#/GUI_T_Banner2")
                return "home_information_duel_domination_lottery";
            string name = path == null ? "" : path.Substring(path.LastIndexOf('/') + 1);
            return name switch
            {
                "CharaLvUp_SEVENS" when path == "file://Special/Images/#/CharaLvUp_SEVENS" => "home_information_sevens_level_cap",
                "Convenient_Banner1" => "home_information_useful_features",
                "GUI_T_KCreport_Banner1" => "home_information_kc_report",
                "Column_Banner1" => "home_information_duel_column",
                "SeriesIntro_Banner1" => "home_information_series_intro",
                "Special11_Banner2" => "home_information_duelist_point",
                "GUI_T_Banner1_PVPRank2" => "home_information_ranked",
                "Campaign142_Banner1" => "home_information_anniversary_countdown",
                "Campaign145_Banner1" => "home_information_daily_dream_packs",
                "Campaign15_Banner1" => "home_information_exp_bonus",
                "Campaign130_Banner1" => "home_information_ninth_anniversary",
                "GUI_T_Banner1_PVPRankCard" => "home_information_ticket_exchange",
                _ => null
            };
        }
        public static bool GenericTitle(string title, string term) => string.IsNullOrWhiteSpace(title)
            || title == term || title == "Button" || title == "button" || title == "vl" || title == "card";
        public static bool? SelectedTab(string title, System.Collections.Generic.IEnumerable<string> rows)
        {
            int kind = 0;
            foreach (string row in rows)
            {
                if (RowPath(row) == null) continue;
                int next = System.Text.RegularExpressions.Regex.IsMatch(row, @"\.list2\.[0-9]+$") ? 2
                    : System.Text.RegularExpressions.Regex.IsMatch(row, @"\.list\.[0-9]+$") ? 1 : 0;
                if (next == 0 || (kind != 0 && kind != next)) return null;
                kind = next;
            }
            if (kind == 0 || !IsTabTitle(title)) return null;
            bool useful = title == "有用的資訊" || title == "Useful Information";
            return useful ? kind == 2 : kind == 1;
        }
        public static string ItemKey(string rowPath, int target, string action = "open") => RowPath(rowPath) is string row
            ? "row:" + row + ":" + action : "target:" + target;
        public static bool SkipContainer(string rowPath, int containedRows)
            => RowPath(rowPath) == null && containedRows > 1;
        public static bool IsTabTitle(string title) => title == "正在進行的活動" || title == "有用的資訊"
            || title == "Ongoing Events" || title == "Useful Information" || title == "Current Events";
        public static bool CanOwn(bool requested, string content, string panel)
            => requested && content == "Single" && panel == "BannerList";
        public static bool HasVisibleArea(float left, float bottom, float right, float top, int width, int height)
            => System.Math.Min(right, width) - System.Math.Max(left, 0) > 40
                && System.Math.Min(top, height) - System.Math.Max(bottom, 0) > 40;
    }
}
