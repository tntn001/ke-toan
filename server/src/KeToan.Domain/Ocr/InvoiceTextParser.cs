using System.Globalization;
using System.Text.RegularExpressions;

namespace KeToan.Domain.Ocr;

/// <summary>Các trường đọc được từ văn bản OCR của một hóa đơn. Trường null là không nhận dạng được.</summary>
public record OcrInvoiceFields(
    string? TemplateCode, string? Series, string? Number, DateOnly? IssueDate,
    string? SellerTaxCode, string? SellerName, string? BuyerTaxCode,
    decimal? TotalBeforeTax, string? VatRate, decimal? VatAmount, decimal? TotalAmount,
    List<string> Warnings);

/// <summary>
/// Nhận dạng các trường chính trên bản in hóa đơn GTGT (mẫu theo NĐ 123/2020) từ văn bản OCR.
/// Chỉ là gợi ý: người dùng luôn kiểm tra lại trước khi lưu.
/// </summary>
public static partial class InvoiceTextParser
{
    public static OcrInvoiceFields Parse(string text, string? ownTaxCode = null)
    {
        var t = Normalize(text);
        var warnings = new List<string>();

        string? series = null, template = null;
        var ms = SeriesRe().Match(t);
        if (ms.Success)
        {
            series = ms.Groups["s"].Value.ToUpperInvariant();
            if (series.Length == 7) { template = series[..1]; series = series[1..]; }
        }
        var mn = NumberRe().Match(t);
        var number = mn.Success ? mn.Groups["n"].Value.TrimStart('0') : null;
        if (number == "") number = "0";

        DateOnly? date = null;
        var md = DateViRe().Match(t);
        if (md.Success) date = MakeDate(md.Groups["d"].Value, md.Groups["m"].Value, md.Groups["y"].Value);
        if (date is null && DateNumRe().Match(t) is { Success: true } mdn) date = MakeDate(mdn.Groups["d"].Value, mdn.Groups["m"].Value, mdn.Groups["y"].Value);

        // Mã số thuế: theo thứ tự xuất hiện; MST trùng MST công ty là người mua.
        var taxCodes = TaxCodeRe().Matches(t).Select(m => Regex.Replace(m.Groups["v"].Value, @"[\s.]", "")).Where(v => v.Length is 10 or 13 or 14)
            .Select(v => v.Length == 13 ? $"{v[..10]}-{v[10..]}" : v).Distinct().ToList();
        string? seller = null, buyer = null;
        if (!string.IsNullOrEmpty(ownTaxCode) && taxCodes.Contains(ownTaxCode))
        {
            buyer = ownTaxCode;
            seller = taxCodes.FirstOrDefault(x => x != ownTaxCode);
        }
        else
        {
            seller = taxCodes.ElementAtOrDefault(0);
            buyer = taxCodes.ElementAtOrDefault(1);
            if (!string.IsNullOrEmpty(ownTaxCode) && taxCodes.Count > 0)
                warnings.Add($"Không thấy MST công ty ({ownTaxCode}) trên hóa đơn.");
        }

        var sn = SellerNameRe().Match(t);
        var sellerName = sn.Success ? sn.Groups["v"].Value.Trim(' ', '.', ':') : null;
        if (string.IsNullOrWhiteSpace(sellerName)) sellerName = null;

        var before = Amount(t, BeforeTaxRe());
        var vat = Amount(t, VatAmountRe());
        var total = Amount(t, TotalRe());
        var mr = RateRe().Match(t);
        var rate = mr.Success ? (mr.Groups["r"].Value is { Length: > 0 } r ? $"{int.Parse(r, CultureInfo.InvariantCulture)}%" : "KCT") : null;

        // Suy ra trường thiếu khi có đủ hai trường còn lại.
        if (before is null && vat is not null && total is not null) before = total - vat;
        else if (vat is null && before is not null && total is not null) vat = total - before;
        else if (total is null && before is not null && vat is not null) total = before + vat;
        if (before is not null && vat is not null && total is not null && Math.Abs(before.Value + vat.Value - total.Value) >= 1)
            warnings.Add($"Tiền hàng + thuế ({before + vat:N0}) khác tổng thanh toán ({total:N0}).");
        if (rate is not null && rate.EndsWith('%') && before is > 0 && vat is not null)
        {
            var expected = Math.Round(before.Value * int.Parse(rate.TrimEnd('%'), CultureInfo.InvariantCulture) / 100m, 0, MidpointRounding.AwayFromZero);
            if (Math.Abs(expected - vat.Value) > 1) warnings.Add($"Tiền thuế ({vat:N0}) khác thuế suất {rate} × tiền hàng ({expected:N0}).");
        }

        var missing = new List<string>();
        if (number is null) missing.Add("số hóa đơn");
        if (series is null) missing.Add("ký hiệu");
        if (date is null) missing.Add("ngày");
        if (seller is null) missing.Add("MST người bán");
        if (total is null) missing.Add("tổng tiền");
        if (missing.Count > 0) warnings.Add("Không nhận dạng được: " + string.Join(", ", missing) + ".");

        return new(template, series, number, date, seller, sellerName, buyer, before, rate, vat, total, warnings);
    }

    /// <summary>Đọc số tiền kiểu Việt Nam: 1.234.567 hoặc 1,234,567 hoặc 1.234.567,50.</summary>
    public static decimal? ParseAmount(string s)
    {
        s = Regex.Replace(s, @"\s", "");
        if (s.Length == 0) return null;
        int dot = s.LastIndexOf('.'), comma = s.LastIndexOf(',');
        string normalized;
        if (dot >= 0 && comma >= 0)
            normalized = dot > comma ? s.Replace(",", "") : s.Replace(".", "").Replace(',', '.');
        else if (dot >= 0 || comma >= 0)
        {
            var sep = dot >= 0 ? '.' : ',';
            var parts = s.Split(sep);
            // Nhóm 3 chữ số sau mọi dấu phân cách → dấu phân cách hàng nghìn.
            normalized = parts.Skip(1).All(p => p.Length == 3) ? string.Concat(parts) : s.Replace(',', '.');
        }
        else normalized = s;
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static decimal? Amount(string t, Regex re)
    {
        foreach (Match m in re.Matches(t))
            if (ParseAmount(m.Groups["v"].Value) is { } v) return v;
        return null;
    }

    private static DateOnly? MakeDate(string d, string m, string y) =>
        int.TryParse(d, out var dd) && int.TryParse(m, out var mm) && int.TryParse(y, out var yy) && mm is >= 1 and <= 12 && yy is > 2000 and < 2100
        && dd >= 1 && dd <= DateTime.DaysInMonth(yy, mm) ? new DateOnly(yy, mm, dd) : null;

    private static string Normalize(string text) =>
        Regex.Replace(text.Normalize(System.Text.NormalizationForm.FormC).Replace(' ', ' ').Replace('：', ':'), @"[ \t]+", " ");

    private const string Paren = @"(?:\s*\([^)\n]*\))?";
    private const string Num = @"(?<v>\d[\d.,]*(?: \d{3})*)";

    [GeneratedRegex(@"K[ýy] hi[ệe]u" + Paren + @"\s*[:.]?\s*(?<s>[0-9][CK]\d{2}[A-Z]{3}|[CK]\d{2}[A-Z]{3})", RegexOptions.IgnoreCase)]
    private static partial Regex SeriesRe();
    [GeneratedRegex(@"(?:^|\s)S[ốo]" + Paren + @"\s*[:.]\s*(?<n>\d{1,8})\b", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex NumberRe();
    [GeneratedRegex(@"Ng[àa]y" + Paren + @"\s*(?<d>\d{1,2})\s*th[áa]ng" + Paren + @"\s*(?<m>\d{1,2})\s*n[ăa]m" + Paren + @"\s*(?<y>\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex DateViRe();
    [GeneratedRegex(@"(?<d>\d{1,2})/(?<m>\d{1,2})/(?<y>\d{4})")]
    private static partial Regex DateNumRe();
    [GeneratedRegex(@"(?:M[ãa] s[ốo] thu[ếe]|MST|Tax code)" + Paren + @"\s*[:.]?\s*(?<v>\d[\d .]{8,16}\d(?:\s*-\s*\d{3})?)", RegexOptions.IgnoreCase)]
    private static partial Regex TaxCodeRe();
    [GeneratedRegex(@"(?:[ĐD][ơo]n v[ịi] b[áa]n h[àa]ng|Ng[ưu][ờo]i b[áa]n|Seller)" + Paren + @"\s*:\s*(?<v>[^\n]+)", RegexOptions.IgnoreCase)]
    private static partial Regex SellerNameRe();
    [GeneratedRegex(@"(?:C[ộo]ng ti[ềe]n h[àa]ng|T[ổo]ng ti[ềe]n ch[ưu]a (?:c[óo] )?thu[ếe]|Th[àa]nh ti[ềe]n tr[ưu][ớo]c thu[ếe])" + Paren + @"\s*:?\s*" + Num, RegexOptions.IgnoreCase)]
    private static partial Regex BeforeTaxRe();
    [GeneratedRegex(@"(?:Ti[ềe]n thu[ếe] GTGT|T[ổo]ng (?:c[ộo]ng )?ti[ềe]n thu[ếe])" + Paren + @"\s*:?\s*" + Num, RegexOptions.IgnoreCase)]
    private static partial Regex VatAmountRe();
    [GeneratedRegex(@"(?:T[ổo]ng c[ộo]ng ti[ềe]n thanh to[áa]n|T[ổo]ng ti[ềe]n thanh to[áa]n|T[ổo]ng c[ộo]ng)" + Paren + @"\s*:?\s*" + Num, RegexOptions.IgnoreCase)]
    private static partial Regex TotalRe();
    [GeneratedRegex(@"Thu[ếe] su[ấa]t" + Paren + @"(?:\s*GTGT" + Paren + @")?\s*:?\s*(?:(?<r>\d{1,2})\s*%|KCT)", RegexOptions.IgnoreCase)]
    private static partial Regex RateRe();
}
