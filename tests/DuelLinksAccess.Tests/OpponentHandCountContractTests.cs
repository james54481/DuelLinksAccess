using System.Globalization;
using Xunit;
namespace DuelLinksAccess.Tests;

public sealed class OpponentHandCountContractTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void ChineseSummaryPreservesOrderAndReadsOpponentHandCount(int opponentHand)
    {
        string text = LocalizationCatalog.ReadCatalog("zh-TW")["duel_field_summary_with_opponent_hand"];
        Assert.Equal($"手牌 1 張。你的場上有 1 隻怪獸、0 張魔法或陷阱。你的墓地 3 張。對手手牌 {opponentHand} 張。對手場上有 1 隻怪獸、0 張魔法或陷阱。對手墓地 0 張。",
            string.Format(CultureInfo.InvariantCulture, text, 1, 1, 0, 3, opponentHand, 1, 0, 0));
    }

    [Fact]
    public void EnglishSummaryReadsDistinctCountsInCorrectOrder()
    {
        string text = LocalizationCatalog.ReadCatalog("en")["duel_field_summary_with_opponent_hand"];
        Assert.Equal("Hand 1. Your field: 2 monsters, 3 spells. Your grave 4. Opponent hand 5. Opponent: 6 monsters, 7 spells. Opponent grave 8.",
            string.Format(CultureInfo.InvariantCulture, text, 1, 2, 3, 4, 5, 6, 7, 8));
    }

    [Fact]
    public void FieldSummaryUsesOnlyOpponentHandCountNotCardIdentity()
    {
        string root = LocalizationCatalogTests.FindRepositoryRoot();
        string source = File.ReadAllText(Path.Combine(root,"src","DuelFieldNavigator.cs"));
        string method = source[source.IndexOf("public string GetFieldSummary()")..source.IndexOf("private static void DumpLocateValues()")];
        Assert.Contains("int oppHand = DuelState.GetCardCount(PlayerOpp, LocateHand);", method);
        Assert.Contains("hand, myMon, mySp, myGr, oppHand, oppMon, oppSp, oppGr", method);
        Assert.DoesNotContain("GetHandCard(", method);
        Assert.DoesNotContain("ResolveCardName(", method);
    }
}