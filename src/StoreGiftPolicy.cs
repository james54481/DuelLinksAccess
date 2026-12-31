using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
namespace DuelLinksAccess
{
    public enum StoreGiftKind { None, Contents, MonthlyDetails, ImportantMatters, LegalTerms, CurrencyTerms }
    public static class StoreGiftPolicy
    {
        public const string ContentsTitle = "專屬贈禮內容";
        public const string DetailsTitle = "每月水晶優惠組合詳情";
        // Two independently observed native controls with the same inferred label.
        public static string EntryKey(string screen, string name, string label)
            => screen == "Store" && label == ContentsTitle && name == "btn"
                ? "store_monthly_gift_details" : null;
        // Verified paid-crystal confirmation only. The Steam overlay owns the
        // subsequent checkout; this warning must not intercept any transaction.
        public static bool IsCrystalPurchaseConfirmation(string screen, string dialog, string body)
            => screen == "Store" && dialog == "HtjsonDialog" && !string.IsNullOrEmpty(body)
                && body.Contains("您將購買以下道具") && body.Contains("確認購買")
                && body.Contains("商品詳情") && body.Contains("商品主體") && body.Contains("取消")
                && (body.Contains("付費水晶") || body.Contains("免費水晶"));

        public static StoreGiftKind Identify(string screen, string dialog, string body)
        {
            if (screen != "Store" || dialog != "HtjsonDialog" || string.IsNullOrEmpty(body))
                return StoreGiftKind.None;
            if (body.TrimStart().StartsWith("虛擬貨幣使用條款", StringComparison.Ordinal)
                && body.Contains("虛擬貨幣條款") && body.Contains("科樂美條款") && body.Contains("水晶"))
                return StoreGiftKind.CurrencyTerms;
            if (body.TrimStart().StartsWith("使用條款", StringComparison.Ordinal)
                && body.Contains("Yu-Gi-Oh! Duel Links") && body.Contains("科樂美數碼娛樂株式會社")
                && body.Contains("科樂美條款") && body.Contains("平台條款"))
                return StoreGiftKind.LegalTerms;
            if (body.Contains("[App內購買]") && body.Contains("水晶的說明")
                && body.Contains("玩家最多可持有"))
                return StoreGiftKind.ImportantMatters;
            if (body.Contains(DetailsTitle) && body.Contains("購買專屬贈禮的特殊加工道具的應用範例"))
                return StoreGiftKind.MonthlyDetails;
            if (body.Contains(ContentsTitle) && body.Contains("每月水晶優惠組合")
                && body.Contains("可獲得以下特殊加工道具"))
                return StoreGiftKind.Contents;
            return StoreGiftKind.None;
        }
        public static string Title(StoreGiftKind kind) => kind == StoreGiftKind.Contents
            ? ContentsTitle : kind == StoreGiftKind.MonthlyDetails ? DetailsTitle : kind == StoreGiftKind.ImportantMatters ? "重要事項"
            : kind == StoreGiftKind.LegalTerms ? "使用條款"
            : kind == StoreGiftKind.CurrencyTerms ? "虛擬貨幣使用條款" : null;

        public static bool IsLegalDocument(StoreGiftKind kind)
            => kind == StoreGiftKind.LegalTerms || kind == StoreGiftKind.CurrencyTerms;

        // Preserve every original nonblank line, breaking only very long lines
        // at a nearby sentence boundary where possible. Never summarize terms.
        public static IEnumerable<string> LegalLines(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) yield break;
            foreach (string raw in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                int start = 0;
                while (raw.Length - start > 150)
                {
                    int count = 150;
                    for (int j = start + 149; j >= start + 55; j--)
                        if ("。；！？;!?".IndexOf(raw[j]) >= 0) { count = j - start + 1; break; }
                    if (start + count < raw.Length && char.IsHighSurrogate(raw[start + count - 1]))
                        count--;
                    yield return raw.Substring(start, count);
                    start += count;
                }
                if (start < raw.Length && !string.IsNullOrWhiteSpace(raw.Substring(start)))
                    yield return raw.Substring(start);
            }
        }
        // Only attach a quantity if the same small native row contains exactly
        // one named processing item and exactly one integral quantity.
        public static bool TryQuantityRow(IEnumerable<string> fields, out string name, out string quantity)
        {
            name = null; quantity = null;
            var values = fields.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToArray();
            if (values.Length != 2) return false;
            foreach (string value in values)
            {
                if (value.EndsWith("加工", StringComparison.Ordinal) && value.Length <= 24)
                    name = value;
                else if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= 0)
                    quantity = value;
            }
            return name != null && quantity != null;
        }
    }
}