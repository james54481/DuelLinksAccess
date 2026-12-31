using System;
namespace DuelLinksAccess
{
    public static class DuelistPointLinkPolicy
    {
        // The public KONAMI site is a separate browser session. Do not copy
        // an in-game URL's private query values, fragment, or credentials.
        public static bool IsExternalCaption(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var compact = string.Concat(text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return compact.Contains("此連結會打開外部網站")
                || compact.Contains("此連結將開啟外部網站")
                || compact.Contains("Thislinkwillopenanexternalwebsite", StringComparison.OrdinalIgnoreCase);
        }

        // 2026-12-28: in the native Store the verified DUELIST POINT banner
        // carries the game's internal api route, not a public URL. Only expose
        // the separately verified public website, never forward that route.
        public static string StorePublicLanding(string nativeUrl, string locale, string visibleCaption)
        {
            var direct = PublicLanding(nativeUrl, locale);
            if (direct != null) return direct;
            if (!IsExternalCaption(visibleCaption)
                || !Uri.TryCreate(nativeUrl, UriKind.Absolute, out var route)
                || route.UserInfo.Length != 0
                || !string.Equals(route.Host, "api", StringComparison.OrdinalIgnoreCase))
                return null;
            return PublicLanding("https://yugioh-duelist-point.konami.net/", locale);
        }

        public static string PublicLanding(string nativeUrl, string locale)
        {
            if (!Uri.TryCreate(nativeUrl, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort
                || uri.UserInfo.Length != 0
                || !string.Equals(uri.Host, "yugioh-duelist-point.konami.net", StringComparison.OrdinalIgnoreCase))
                return null;
            return "https://yugioh-duelist-point.konami.net/"
                + (string.Equals(locale, "zh-TW", StringComparison.OrdinalIgnoreCase) ? "?language=zh-tw" : "");
        }
    }
}