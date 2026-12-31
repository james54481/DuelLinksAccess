using Xunit;
namespace DuelLinksAccess.Tests
{
    public class DuelistPointLinkPolicyTests
    {
        [Theory]
        [InlineData("duellinks://api/example?private=x", "※此連結會打開外部網站", "https://yugioh-duelist-point.konami.net/?language=zh-tw")]
        [InlineData("duellinks://api/example", "其他功能", null)]
        [InlineData("duellinks://other/example", "※此連結會打開外部網站", null)]
        [InlineData("https://legal.konami.com/kde/yugioh-duelist-point/", "※此連結會打開外部網站", null)]
        public void RecognizedNativeStoreBannerUsesOnlyPublicLanding(string route, string caption, string expected)
            => Assert.Equal(expected, DuelistPointLinkPolicy.StorePublicLanding(route, "zh-TW", caption));
        [Theory]
        [InlineData("https://yugioh-duelist-point.konami.net/?token=private", "zh-TW", "https://yugioh-duelist-point.konami.net/?language=zh-tw")]
        [InlineData("https://yugioh-duelist-point.konami.net/#private", "en", "https://yugioh-duelist-point.konami.net/")]
        [InlineData("https://legal.konami.com/kde/yugioh-duelist-point/", "zh-TW", null)]
        [InlineData("https://yugioh-duelist-point.konami.net.example.org/", "zh-TW", null)]
        [InlineData("https://user@yugioh-duelist-point.konami.net/", "zh-TW", null)]
        [InlineData("http://yugioh-duelist-point.konami.net/", "zh-TW", null)]
        [InlineData("https://yugioh-duelist-point.konami.net:444/", "zh-TW", null)]
        [InlineData(null, "zh-TW", null)]
        public void OnlyVerifiedOfficialHostOpensPublicLanding(string origin, string locale, string expected)
            => Assert.Equal(expected, DuelistPointLinkPolicy.PublicLanding(origin, locale));
    }
}