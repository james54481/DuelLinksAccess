using Xunit;

namespace DuelLinksAccess.Tests
{
    public class ShopLineupPolicyTests
    {
        [Theory]
        [InlineData("Shop.Lineup.data.group.rec.pickup.list.810501", "rec")]
        [InlineData("$.Shop.Lineup.data.group.box.arrange.filter", "box")]
        [InlineData("Shop.Lineup.data.group.structure", "structure")]
        [InlineData("Other.Shop.Lineup.data.group.box", null)]
        [InlineData("Shop.Lineup.data.group.", null)]
        public void UsesExactShopGroupBindings(string path, string expected)
            => Assert.Equal(expected, ShopLineupPolicy.Group(path));

        [Theory]
        [InlineData("Shop.Lineup.olddata.group.old", "old")]
        [InlineData("$.Shop.Lineup.olddata.group.old.arrange.filter", "old")]
        [InlineData("Shop.Lineup.olddata.group.old.category.old.data.now.list.116001", "old")]
        [InlineData("Shop.Lineup.olddata.group.oldother.arrange.filter", null)]
        [InlineData("Other.Shop.Lineup.olddata.group.old", null)]
        public void HandlesOnlyTheObservedArchivePath(string path, string expected)
            => Assert.Equal(expected, ShopLineupPolicy.Group(path));

        [Theory]
        [InlineData("1000014600100000016", "Energy of Gigarays")]
        [InlineData("1000014300100000016", "Maximum Gustav")]
        [InlineData("1000014270100000016", "Phantom of Rebellion")]
        [InlineData("1000013970100000016", "Fantastic Arc")]
        [InlineData("1000013940100000016", "Force of Infinity")]
        [InlineData("1000013910100000016", "Chaotic Soldiers")]
        [InlineData("1000013880100000016", "Idea of Armageddon")]
        [InlineData("1000013610100000016", "Pendulum Genesis")]
        [InlineData("1000013580100000016", "Arts of Atlantis")]
        [InlineData("1000013340100000016", "Darkness Gimmick")]
        [InlineData("1000013310100000016", "The King of Vermilion")]
        [InlineData("1000013100100000016", "Eternal Stream")]
        [InlineData("1000013070100000016", "Sign of Harpies")]
        [InlineData("1000013040100000016", "Antinomic Theory")]
        [InlineData("1000013010100000016", "Photon of Galaxy")]
        [InlineData("1000012800100000016", "Infinite Ray")]
        [InlineData("1000012770100000016", "Rage of Volcano")]
        [InlineData("1000012740100000016", "Shark Fang")]
        [InlineData("1000012710100000016", "Voltage of the Metal")]
        [InlineData("1000012530100000016", "Shining Hope")]
        [InlineData("1000012500100000016", "Arena of Sanctuary")]
        [InlineData("1000012470100000016", "Infernity Destruction")]
        [InlineData("1000012440100000016", "Chronicle of Glory")]
        [InlineData("1000012410100000016", "Witch's Sorcery")]
        [InlineData("1000012380100000016", "Flames of the Heart")]
        [InlineData("1000012200100000016", "Truth Universe")]
        [InlineData("1000012020100000016", "Fortress of Gears")]
        [InlineData("1000011990100000016", "Judgement Force")]
        [InlineData("1000011960100000016", "Masters of Shadow")]
        [InlineData("1000011810100000016", "Future Horizon")]
        [InlineData("1000011780100000016", "Soul of Resurrection")]
        [InlineData("1000011750100000016", "Aerial Assault")]
        [InlineData("1000011720100000016", "Spirit of the Beast")]
        [InlineData("1000011600100000016", "Dark Dimension")]
        [InlineData("1000011570100000016", "Valhalla Calling")]
        [InlineData("1000011540100000016", "Curse of Dread")]
        [InlineData("1000011510100000016", "Cybernetic Rebellion")]
        [InlineData("1000011480100000016", "Guardians of Rock")]
        [InlineData("1000011450100000016", "Blazing Rose")]
        [InlineData("1000011330100000016", "Lords of Shining")]
        [InlineData("1000011300100000016", "Warriors Unite")]
        [InlineData("1000011270100000016", "Dimension of the Wizards")]
        [InlineData("1000011240100000016", "Absolute Inferno")]
        [InlineData("1000011210100000016", "Tornado of Phantoms")]
        [InlineData("1000011090100000016", "Revolution Beginning")]
        [InlineData("1000011060100000016", "Secrets of the Ancients")]
        [InlineData("1000011030100000016", "Blackstorm Rising")]
        [InlineData("1000011000100000016", "Power of Bravery")]
        [InlineData("1000010910100000016", "Stardust Acceleration")]
        [InlineData("1000010880100000016", "Gaia Genesis")]
        [InlineData("1000010850100000016", "Empire of Scarlet")]
        [InlineData("1000010820100000016", "Burning Nova")]
        [InlineData("1000010790100000016", "Clash of Wings")]
        [InlineData("1000010730100000016", "Crusaders' Battlegrounds")]
        [InlineData("1000010670100000016", "Visions of Ice")]
        [InlineData("1000010640100000016", "Valiant Souls")]
        [InlineData("1000010610100000016", "Rampage of the Forest")]
        [InlineData("1000010580100000016", "Abyss Encounters")]
        [InlineData("1000010550100000016", "Resonance of Contrast")]
        [InlineData("1000010490100000016", "Primal Burst")]
        [InlineData("1000010460100000016", "Blades of Spirits")]
        [InlineData("1000010430100000016", "Galactic Origin")]
        [InlineData("1000010400100000016", "Servants of Kings")]
        [InlineData("1000010370100000016", "Generation Next")]
        [InlineData("1000010340100000016", "Echoes of Silence")]
        [InlineData("1000010310100000016", "Electric Overload")]
        [InlineData("1000010280100000016", "Dawn of Destiny")]
        [InlineData("1000010250100000016", "Crimson Kingdom")]
        [InlineData("1000010220100000016", "Land of the Titans")]
        [InlineData("1000010190100000016", "Chaotic Compliance")]
        [InlineData("1000010160100000016", "Wonder of the Sky")]
        [InlineData("1000010130100000016", "Valkyrie's Rage")]
        [InlineData("1000010040100000016", "Flame of the Tyrant")]
        [InlineData("1000010030100000016", "Neo-Impact")]
        [InlineData("1000010020100000016", "Age of Discovery")]
        [InlineData("1000010010100000016", "The Ultimate Rising")]
        public void ResolvesExactArchivedBoxIdFromNativeRoute(string id, string expected)
        {
            var link = $"menu://push.content/Prefabs/Menu/Shop2?PackID={id}&item_type=2&route=1&tracking=SL000006";
            Assert.Equal(expected, ShopLineupPolicy.ConfirmedBoxName(ShopLineupPolicy.BoxPackId(link)));
        }

        [Theory]
        [InlineData("rec", "rec", false, true)]
        [InlineData("box", "rec", false, false)]
        [InlineData("box", "rec", true, true)]
        [InlineData(null, "rec", false, true)]
        [InlineData("box", null, false, true)]
        public void HidesOtherGroupContentButKeepsTabsAndSharedNavigation(string group, string selected, bool tab, bool expected)
            => Assert.Equal(expected, ShopLineupPolicy.KeepGroup(group, selected, tab));

        [Theory]
        [InlineData("card", true, true, "shop_lineup_card")]
        [InlineData("btn", true, true, "shop_lineup_info")]
        [InlineData("btn", true, false, null)]
        [InlineData("card", false, true, null)]
        public void RetainsDistinctProductAndInfoActions(string go, bool link, bool info, string expected)
            => Assert.Equal(expected, ShopLineupPolicy.Role(go, link, info));

        [Theory]
        [InlineData("menu://push.content/Prefabs/Menu/Shop2?PackID=123&item_type=2", true)]
        [InlineData("webapi://Shop.buy", false)]
        [InlineData("menu://push.dialog/ConfirmPurchase", false)]
        [InlineData("https://example.com/Shop2", false)]
        [InlineData(null, false)]
        public void SyntheticOpenOnlyAllowsTheNativeProductView(string link, bool expected)
            => Assert.Equal(expected, ShopLineupPolicy.IsProductView(link));

        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        public void HidesOnlyAnUnidentifiedDuplicateWithASameRowProductEntry(bool productEntry, bool cardIdentity, bool expected)
            => Assert.Equal(expected, ShopLineupPolicy.SuppressUnidentifiedPreview(productEntry, cardIdentity));

        [Theory]
        [InlineData("menu://push.content/Prefabs/Menu/Shop2?PackID=1000081050100000016&item_type=2&route=1", "1000081050100000016")]
        [InlineData("menu://push.content/Prefabs/Menu/Shop2?item_type=2&PackID=123", "123")]
        [InlineData("menu://push.content/Prefabs/Menu/Shop2?PackID=123&item_type=3", null)]
        [InlineData("menu://push.content/Prefabs/Menu/Shop2?PackID=123&PackID=124&item_type=2", null)]
        [InlineData("webapi://Shop.buy?PackID=123&item_type=2", null)]
        public void BoxIdentityUsesExactNativeProductId(string link, string expected)
            => Assert.Equal(expected, ShopLineupPolicy.BoxPackId(link));

        [Theory]
        [InlineData("迷你卡盒", null)]
        [InlineData("最近查看過的卡盒/超速決鬥", null)]
        [InlineData("Super Mini Box", null)]
        [InlineData("file://Shop/21/#/PackTitle", null)]
        [InlineData("140089763", null)]
        [InlineData("Law of Justice", "Law of Justice")]
        [InlineData("  星空的引導  ", "星空的引導")]
        public void TypeArtworkAndPlaceholderAreNotBoxNames(string value, string expected)
            => Assert.Equal(expected, ShopLineupPolicy.ValidateBoxName(value));

        [Fact]
        public void KnownBoxNameDoesNotGuessOtherPacksOrRepeatTheName()
        {
            Assert.Equal("Chaos Ritual Summon", ShopLineupPolicy.ConfirmedBoxName("1000081050100000016"));
            Assert.Null(ShopLineupPolicy.ConfirmedBoxName("1000081050100000017"));
            Assert.Equal("Law of Justice，迷你卡盒", ShopLineupPolicy.AddBoxName("迷你卡盒", "Law of Justice"));
            Assert.Equal("LAW OF JUSTICE，迷你卡盒", ShopLineupPolicy.AddBoxName("LAW OF JUSTICE，迷你卡盒", "Law of Justice"));
        }

        [Theory]
        [InlineData("Shop.Lineup.data.group.item.category.etc.data.now.list.6001","item","etc")]
        [InlineData("Shop.Lineup.data.group.item.category.accessory.data.now.list.4044","item","accessory")]
        [InlineData("Shop.Lineup.data.group.item.category.homeitem.data.now.list.21009","item","homeitem")]
        [InlineData("Shop.Lineup.data.group.sp.category.deckbuild.data.now.list.810101","sp","deckbuild")]
        [InlineData("Shop.Lineup.data.group.sp.category.bundle.data.now.list.1000021230120147016","sp","bundle")]
        [InlineData("Shop.Lineup.data.group.sp.category.dpass.data.now.list.1000080740100200016","sp","dpass")]
        [InlineData("Shop.Lineup.data.group.sp.category.deckbuild.data.now.list.810101.footer","sp",null)]
        [InlineData("Shop.Lineup.data.group.item.category.etc.data.now.list.6001","sp",null)]
        [InlineData("Shop.Lineup.data.group.item.category.etc.data.now.list.abc","item",null)]
        public void SupplementRequiresExactNativeRows(string path,string group,string expected)
            => Assert.Equal(expected,ShopLineupPolicy.SupplementCategory(path,group));

        [Theory]
        [InlineData("etc","menu://push.content/Prefabs/Menu/Shop2?item_type=3&route=1",true)]
        [InlineData("accessory","menu://push.content/Prefabs/Menu/Shop2?item_type=3",true)]
        [InlineData("homeitem","menu://push.content/Prefabs/Menu/Shop2?item_type=3",true)]
        [InlineData("dpass","menu://push.content/Prefabs/Menu/Shop2?item_type=7",true)]
        [InlineData("deckbuild","menu://push.content/Prefabs/Menu/Shop2?PackID=1000081010100000001&item_type=2",true)]
        [InlineData("deckbuild","menu://push.content/Prefabs/Menu/Shop2?item_type=2",false)]
        [InlineData("bundle","webapi://Shop.buy",false)]
        [InlineData("etc","menu://push.content/Prefabs/Menu/Shop2?item_type=3&item_type=7",false)]
        [InlineData("etc","https://example.com/Shop2?item_type=3",false)]
        [InlineData("dpass","menu://push.content/Prefabs/Menu/Shop2?item_type=3",false)]
        public void SupplementOnlyOpensMatchingNativeProductViews(string category,string link,bool expected)
            => Assert.Equal(expected,ShopLineupPolicy.SupplementProductRoute(category,link));

        [Fact]
        public void TranslatesOnlyWholeStatusTokens()
            => Assert.Equal("New World, 特價, 新品, Sale Dragon", ShopLineupPolicy.Status("New World, Sale, New, Sale Dragon", "特價", "新品"));
    }
}
