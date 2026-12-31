using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelLinksAccess
{
    internal static class ShopLineupPolicy
    {
        internal const string ArchivedGroup = "old";
        internal static bool IsArchivedBinding(string path) =>
            Regex.IsMatch(path ?? "", @"^(?:\$\.)?Shop\.Lineup\.olddata\.group\.old(?:\.|$)");

        internal static string Group(string path)
        {
            if (IsArchivedBinding(path)) return ArchivedGroup;
            var match = Regex.Match(path ?? "", @"^(?:\$\.)?Shop\.Lineup\.data\.group\.([A-Za-z0-9_]+)(?:\.|$)");
            return match.Success ? match.Groups[1].Value : null;
        }
        internal static bool KeepGroup(string itemGroup, string selectedGroup, bool tab)
            => tab || itemGroup == null || selectedGroup == null || itemGroup == selectedGroup;

        internal static string Role(string goName, bool hasProductLink, bool hasInfoLink)
            => goName == "card" && hasProductLink ? "shop_lineup_card"
                : goName == "btn" && hasInfoLink ? "shop_lineup_info" : null;

        internal static string BoxPackId(string link)
        {
            if (!IsProductView(link)) return null;
            string query = link.Substring(link.IndexOf('?') + 1);
            var fields = query.Split('&');
            if (!fields.Contains("item_type=2", StringComparer.Ordinal)) return null;
            var ids = fields.Where(f => f.StartsWith("PackID=", StringComparison.Ordinal)).ToArray();
            if (ids.Length != 1) return null;
            string id = ids[0].Substring("PackID=".Length);
            return Regex.IsMatch(id, @"^[0-9]{1,20}$") ? id : null;
        }

        internal static string ValidateBoxName(string candidate)
        {
            string value = candidate?.Trim();
            if (string.IsNullOrEmpty(value) || value.Length > 85 || !value.Any(char.IsLetter)
                || value.StartsWith("IDS_", StringComparison.OrdinalIgnoreCase)
                || value.IndexOfAny(new[] { '/', '／', '%', '<', '>', '\r', '\n' }) >= 0
                || Regex.IsMatch(value, @"^(?:(?:最新|最近查看過的|推薦)?(?:超迷你|迷你|主)?卡盒|飛速決鬥|超速決鬥|(?:(?:super )?mini |main )?box|card pack|pack|button|unknown|new|sale)$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return null;
            return value;
        }

        // Only exact PackIDs from native shop rows, cross-checked against visible
        // cover art and KONAMI's BOX announcements. The list order is not used
        // at runtime; boxes outside this verified set stay unnamed.
        internal static string ConfirmedBoxName(string packId) => packId switch
        {
            "1000081010100000001" => "Resonating Omega Effect",
            "1000080880100000001" => "Gladimagia of Unity",
            "1000080810100000001" => "Crimson Volcalize",
            "1000021230100000016" => "Law of Justice",
            "1000021200100000016" => "Shooting Majesty",
            "1000021130100000016" => "Destruction Geas",
            "1000020890100000016" => "Princess of Aqua",
            "1000020660100000016" => "Shadow Eyes",
            "1000020630100000016" => "The End of Dominion",
            "1000020560100000016" => "Red Supernova",
            "1000020330100000016" => "President of Machinex",
            "1000020300100000016" => "Destroyer Phoenix",
            "1000020070100000016" => "Prime of Stream",
            "1000020040100000016" => "Ark of Seventh",
            "1000019810100000016" => "Zodiac Destiny",
            "1000019780100000016" => "Predator of the Abyss",
            "1000019560100000016" => "Savage Shot",
            "1000019340100000016" => "The Ultimate Chaos",
            "1000019310100000016" => "Wing of Genesis",
            "1000019100100000016" => "Millennium Duel",
            "1000018840100000016" => "Chaos Voltage",
            "1000018630100000016" => "History of the Victor",
            "1000018420100000016" => "Scarred Resonance",
            "1000018340100000016" => "Rebirth of Flame",
            "1000018140100000016" => "Rainbow Overdrive",
            "1000017930100000016" => "Starving Venom",
            "1000017690100000016" => "Majestic Magic",
            "1000017660100000016" => "Ray of Aura",
            "1000017470100000016" => "Destroyer of the Phantasm",
            "1000017430100000016" => "Borrelsword Slash",
            "1000017210100000016" => "Scream of Resistance",
            "1000017180100000016" => "Striker Expansion",
            "1000016940100000016" => "Tachyon of Galaxy",
            "1000016740100000016" => "Phoenix Blaze",
            "1000016690100000016" => "Explosion of Meteor",
            "1000016650100000016" => "Deep Emotion",
            "1000016470100000016" => "World of Barian",
            "1000016310100000016" => "Zillion Thunder",
            "1000016280100000016" => "Wings of Clearness",
            "1000016130100000016" => "Solflare Lightning",
            "1000016100100000016" => "Pulse of the Quasars",
            "1000015950100000016" => "Raider's Requiem",
            "1000015920100000016" => "Lord of Borrel",
            "1000015770100000016" => "Future Circuit",
            "1000015740100000016" => "Arms of Giant",
            "1000015710100000016" => "Braver Victory",
            "1000015680100000016" => "Stage of Trickstar",
            "1000015650100000016" => "Link Revolution",
            "1000015290100000016" => "Stars of Synchro",
            "1000014960100000016" => "Shining Sunrise",
            "1000014930100000016" => "Heart of Xyz",
            "1000014630100000016" => "Cross Dimension",
            "1000081050100000016" => "Chaos Ritual Summon",
            "1000080950100000016" => "Destructor of Explosion",
            "1000080890100000016" => "Eternal Genesis",
            "1000080820100000016" => "Dark Meteor of Skybreaker",
            "1000080740100000016" => "The Distant Neo Space",
            "1000080630100000016" => "Extreme Overlord",
            "1000080530100000016" => "Flash of Shining Flare",
            "1000080500100000016" => "Eternal Galaxy Road",
            "1000080420100000016" => "Blazing Chemicalization",
            "1000080340100000016" => "Requiem of Collapse",
            "1000080280100000016" => "Fusion of Revolution",
            "1000080250100000016" => "Galactica Go Rush",
            "1000080220100000016" => "Transcendence Miragias",
            "1000080180100000016" => "Heavy Strike Excavator",
            "1000080140100000016" => "Steel Kaleidomirror",
            "1000080100100000016" => "Evolving Rising Heart",
            "1000080070100000016" => "Genesis Maximum",
            "1000080040100000016" => "Heavy Metal Scream",
            "1000080010100000016" => "Sevens New Road",
            // 76 boxes in the separate native archive, in the order observed.
            "1000014600100000016" => "Energy of Gigarays",
            "1000014300100000016" => "Maximum Gustav",
            "1000014270100000016" => "Phantom of Rebellion",
            "1000013970100000016" => "Fantastic Arc",
            "1000013940100000016" => "Force of Infinity",
            "1000013910100000016" => "Chaotic Soldiers",
            "1000013880100000016" => "Idea of Armageddon",
            "1000013610100000016" => "Pendulum Genesis",
            "1000013580100000016" => "Arts of Atlantis",
            "1000013340100000016" => "Darkness Gimmick",
            "1000013310100000016" => "The King of Vermilion",
            "1000013100100000016" => "Eternal Stream",
            "1000013070100000016" => "Sign of Harpies",
            "1000013040100000016" => "Antinomic Theory",
            "1000013010100000016" => "Photon of Galaxy",
            "1000012800100000016" => "Infinite Ray",
            "1000012770100000016" => "Rage of Volcano",
            "1000012740100000016" => "Shark Fang",
            "1000012710100000016" => "Voltage of the Metal",
            "1000012530100000016" => "Shining Hope",
            "1000012500100000016" => "Arena of Sanctuary",
            "1000012470100000016" => "Infernity Destruction",
            "1000012440100000016" => "Chronicle of Glory",
            "1000012410100000016" => "Witch's Sorcery",
            "1000012380100000016" => "Flames of the Heart",
            "1000012200100000016" => "Truth Universe",
            "1000012020100000016" => "Fortress of Gears",
            "1000011990100000016" => "Judgement Force",
            "1000011960100000016" => "Masters of Shadow",
            "1000011810100000016" => "Future Horizon",
            "1000011780100000016" => "Soul of Resurrection",
            "1000011750100000016" => "Aerial Assault",
            "1000011720100000016" => "Spirit of the Beast",
            "1000011600100000016" => "Dark Dimension",
            "1000011570100000016" => "Valhalla Calling",
            "1000011540100000016" => "Curse of Dread",
            "1000011510100000016" => "Cybernetic Rebellion",
            "1000011480100000016" => "Guardians of Rock",
            "1000011450100000016" => "Blazing Rose",
            "1000011330100000016" => "Lords of Shining",
            "1000011300100000016" => "Warriors Unite",
            "1000011270100000016" => "Dimension of the Wizards",
            "1000011240100000016" => "Absolute Inferno",
            "1000011210100000016" => "Tornado of Phantoms",
            "1000011090100000016" => "Revolution Beginning",
            "1000011060100000016" => "Secrets of the Ancients",
            "1000011030100000016" => "Blackstorm Rising",
            "1000011000100000016" => "Power of Bravery",
            "1000010910100000016" => "Stardust Acceleration",
            "1000010880100000016" => "Gaia Genesis",
            "1000010850100000016" => "Empire of Scarlet",
            "1000010820100000016" => "Burning Nova",
            "1000010790100000016" => "Clash of Wings",
            "1000010730100000016" => "Crusaders' Battlegrounds",
            "1000010670100000016" => "Visions of Ice",
            "1000010640100000016" => "Valiant Souls",
            "1000010610100000016" => "Rampage of the Forest",
            "1000010580100000016" => "Abyss Encounters",
            "1000010550100000016" => "Resonance of Contrast",
            "1000010490100000016" => "Primal Burst",
            "1000010460100000016" => "Blades of Spirits",
            "1000010430100000016" => "Galactic Origin",
            "1000010400100000016" => "Servants of Kings",
            "1000010370100000016" => "Generation Next",
            "1000010340100000016" => "Echoes of Silence",
            "1000010310100000016" => "Electric Overload",
            "1000010280100000016" => "Dawn of Destiny",
            "1000010250100000016" => "Crimson Kingdom",
            "1000010220100000016" => "Land of the Titans",
            "1000010190100000016" => "Chaotic Compliance",
            "1000010160100000016" => "Wonder of the Sky",
            "1000010130100000016" => "Valkyrie's Rage",
            "1000010040100000016" => "Flame of the Tyrant",
            "1000010030100000016" => "Neo-Impact",
            "1000010020100000016" => "Age of Discovery",
            "1000010010100000016" => "The Ultimate Rising",
            _ => null
        };

        // Special/item entries use native lineup row bindings, not their image art.
        internal static string SupplementCategory(string row, string group)
        {
            if (group != "item" && group != "sp") return null;
            var m = Regex.Match(row ?? "", @"^Shop\.Lineup\.data\.group\." + group
                + @"\.category\.([a-z]+)\.data\.now\.list\.[0-9]+$");
            if (!m.Success) return null;
            string category = m.Groups[1].Value;
            return (group == "item" && (category == "etc" || category == "accessory" || category == "homeitem"))
                || (group == "sp" && (category == "deckbuild" || category == "bundle" || category == "dpass"))
                ? category : null;
        }

        internal static bool SupplementProductRoute(string category, string link)
        {
            if (!IsProductView(link)) return false;
            string expected = category switch {
                "deckbuild" => "2", "etc" or "accessory" or "homeitem" => "3", "dpass" => "7", _ => null
            };
            if (expected == null) return false;
            var types = link.Substring(link.IndexOf('?')+1).Split('&')
                .Where(field => field.StartsWith("item_type=", StringComparison.Ordinal)).ToArray();
            return types.Length == 1 && types[0] == "item_type=" + expected
                && (category != "deckbuild" || BoxPackId(link) != null);
        }

        internal static string AddBoxName(string label, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return label;
            if (string.IsNullOrWhiteSpace(label)) return name;
            if (label.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return label;
            return name + "，" + label;
        }

        internal static bool SuppressUnidentifiedPreview(bool hasSameRowProductEntry, bool hasCardIdentity)
            => hasSameRowProductEntry && !hasCardIdentity;

        // Only the observed native shop view route. Never dispatch infolink,
        // webapi, purchase or other command URLs as a synthetic product entry.
        internal static bool IsProductView(string link) => link != null
            && link.StartsWith("menu://push.content/Prefabs/Menu/Shop2?", StringComparison.Ordinal);

        // Only mod-added status tokens are translated, never card or box names.
        internal static string Status(string label, string sale, string fresh)
            => string.Join(", ", (label ?? "").Split(',').Select(part =>
                part.Trim() == "Sale" ? sale : part.Trim() == "New" ? fresh : part.Trim()));
    }
}
