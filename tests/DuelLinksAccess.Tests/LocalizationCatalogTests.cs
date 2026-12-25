using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class LocalizationCatalogTests
{
    private static readonly Regex LiteralLookupRegex = new(
        "Loc\\.Get\\(\\s*\"(?<key>[^\"]+)\"", RegexOptions.Compiled);

    [Theory]
    [InlineData("en", 1089)]
    [InlineData("zh-TW", 1089)]
    public void Catalog_HasNoDuplicateDefinitions(string locale, int count)
    {
        // ReadCatalog rejects duplicate JSON keys rather than silently overwriting.
        Assert.Equal(count, LocalizationCatalog.ReadCatalog(locale).Count);
    }

    [Fact]
    public void Catalog_DefinesEveryLiteralLookup()
    {
        string root = FindRepositoryRoot();
        var definitions = LocalizationCatalog.ReadCatalog("en");
        string[] missing = Directory.GetFiles(Path.Combine(root, "src"), "*.cs",
                SearchOption.AllDirectories)
            .SelectMany(path => LiteralLookupRegex.Matches(File.ReadAllText(path)))
            .Select(match => match.Groups["key"].Value).Distinct(StringComparer.Ordinal)
            .Where(key => !definitions.ContainsKey(key)).OrderBy(key => key).ToArray();
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("zh-TW")]
    public void Catalog_HasValidCompositeFormatStrings(string locale)
    {
        object[] arguments = Enumerable.Range(0, 100).Cast<object>().ToArray();
        var invalid = LocalizationCatalog.ReadCatalog(locale)
            .Where(entry => !CanFormat(entry.Value, arguments)).Select(entry => entry.Key);
        Assert.Empty(invalid);
    }

    [Fact]
    public void ShopIntroductionFallbackDistinguishesUnnamedCardsByPosition()
    {
        string template = LocalizationCatalog.ReadCatalog("zh-TW")["shop_intro_card_position"];
        Assert.Equal("第 2 張展示卡片", string.Format(CultureInfo.InvariantCulture, template, 2));
        Assert.NotEqual(string.Format(CultureInfo.InvariantCulture, template, 1),
            string.Format(CultureInfo.InvariantCulture, template, 2));
    }

    [Theory]
    [InlineData("zh-TW", "傳送門鑰匙 ×7", "已領取傳送門鑰匙 ×7，按 Enter 確定。")]
    [InlineData("zh-TW", "金幣 ×250", "已領取金幣 ×250，按 Enter 確定。")]
    [InlineData("en", "Gate Keys ×7", "Received Gate Keys ×7. Press Enter to confirm.")]
    public void CompactRewardNamesTheReceivedItemAndPreservesConfirmation(string locale, string reward, string expected)
        => Assert.Equal(expected, string.Format(CultureInfo.InvariantCulture,
            LocalizationCatalog.ReadCatalog(locale)["claim_reward_confirm_line"], reward));

    [Theory]
    [InlineData("zh-TW", "duel_face_down_monster", "裡側守備表示")]
    [InlineData("zh-TW", "duel_face_down_spell_trap", "裡側表示")]
    [InlineData("en", "duel_face_down_monster", "Face-down Defense Position")]
    [InlineData("en", "duel_face_down_spell_trap", "Face-down")]
    public void HiddenFieldCardSpeaksPositionWithoutRedundantType(string locale, string key, string expected)
        => Assert.Equal(expected, LocalizationCatalog.ReadCatalog(locale)[key]);

    private static bool CanFormat(string template, object[] arguments)
    {
        try { string.Format(CultureInfo.InvariantCulture, template, arguments); return true; }
        catch (FormatException) { return false; }
    }

    internal static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DuelLinksAccess.csproj")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Repository root not found");
    }
}
