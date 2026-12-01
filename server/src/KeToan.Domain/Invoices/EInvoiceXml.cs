using System.Globalization;
using System.Xml.Linq;
using KeToan.Domain.Common;

namespace KeToan.Domain.Invoices;

/// <summary>
/// Đọc file XML hóa đơn điện tử theo định dạng chuẩn dữ liệu của Tổng cục Thuế (QĐ 1450/QĐ-TCT, thẻ HDon/DLHDon/TTChung/NDHDon).
/// Tên thẻ không phân biệt namespace; chấp nhận file bọc ngoài (ví dụ thông điệp TDiep) miễn có thẻ HDon.
/// </summary>
public static class EInvoiceXml
{
    public static Invoice Parse(string xml)
    {
        XDocument doc;
        try { doc = XDocument.Parse(xml); }
        catch (Exception) { throw new DomainException("File không phải XML hợp lệ."); }

        var hdon = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "HDon")
                   ?? throw new DomainException("Không tìm thấy thẻ HDon: file không phải hóa đơn điện tử theo định dạng của cơ quan thuế.");
        var dl = Child(hdon, "DLHDon") ?? throw new DomainException("Thiếu thẻ DLHDon.");
        var tt = Child(dl, "TTChung") ?? throw new DomainException("Thiếu thẻ TTChung.");
        var nd = Child(dl, "NDHDon") ?? throw new DomainException("Thiếu thẻ NDHDon.");
        var ban = Child(nd, "NBan");
        var mua = Child(nd, "NMua");
        var tToan = Child(nd, "TToan");

        var inv = new Invoice
        {
            TemplateCode = Text(tt, "KHMSHDon"),
            Series = Text(tt, "KHHDon") ?? "",
            Number = Text(tt, "SHDon") ?? throw new DomainException("Thiếu số hóa đơn (SHDon)."),
            IssueDate = DateOnly.TryParse(Text(tt, "NLap"), CultureInfo.InvariantCulture, out var d) ? d
                : throw new DomainException("Thiếu hoặc sai ngày lập hóa đơn (NLap)."),
            Currency = Text(tt, "DVTTe") ?? "VND",
            ExchangeRate = Dec(Text(tt, "TGia")) ?? 1,
            PaymentMethod = Text(tt, "HTTToan"),
            TaxAuthorityCode = Text(hdon, "MCCQT"),
            SellerTaxCode = (ban is null ? null : Text(ban, "MST")) ?? "",
            SellerName = (ban is null ? null : Text(ban, "Ten")) ?? "",
            SellerAddress = ban is null ? null : Text(ban, "DChi"),
            BuyerTaxCode = mua is null ? null : Text(mua, "MST"),
            BuyerName = mua is null ? null : Text(mua, "Ten"),
            BuyerAddress = mua is null ? null : Text(mua, "DChi"),
        };
        if (inv.SellerTaxCode.Length == 0) throw new DomainException("Thiếu mã số thuế người bán.");

        var items = Child(nd, "DSHHDVu")?.Elements().Where(e => e.Name.LocalName == "HHDVu").ToList() ?? [];
        var n = 0;
        foreach (var it in items)
        {
            var kind = int.TryParse(Text(it, "TChat"), out var k) ? k : 1;
            if (kind == 4) continue; // dòng ghi chú
            var amount = Dec(Text(it, "ThTien")) ?? 0;
            if (kind == 3 && amount > 0) amount = -amount; // chiết khấu thương mại giảm trừ
            var rate = NormalizeRate(Text(it, "TSuat"));
            inv.Lines.Add(new InvoiceLine
            {
                LineNo = ++n, Kind = kind, Name = Text(it, "THHDVu") ?? "", Unit = Text(it, "DVTinh"),
                Quantity = Dec(Text(it, "SLuong")), UnitPrice = Dec(Text(it, "DGia")), Amount = amount, VatRate = rate,
                VatAmount = Dec(Text(it, "TThue")) ?? 0, // một số nhà cung cấp ghi tiền thuế từng dòng
            });
        }

        // Tiền thuế lấy theo bảng tổng hợp thuế suất (LTSuat) nếu có, phân bổ cho các dòng cùng thuế suất.
        var summary = tToan is null ? [] : tToan.Descendants().Where(e => e.Name.LocalName == "LTSuat")
            .Select(e => (Rate: NormalizeRate(Text(e, "TSuat")), Amount: Dec(Text(e, "ThTien")) ?? 0, Tax: Dec(Text(e, "TThue")) ?? 0)).ToList();
        foreach (var s in summary)
        {
            var group = inv.Lines.Where(l => l.VatRate == s.Rate).ToList();
            if (group.Count == 0) continue;
            if (group.Sum(l => l.VatAmount) == s.Tax) continue;
            Allocate(group, s.Tax);
        }

        inv.TotalBeforeTax = (tToan is null ? null : Dec(Text(tToan, "TgTCThue"))) ?? inv.Lines.Sum(l => l.Amount);
        inv.TotalTax = (tToan is null ? null : Dec(Text(tToan, "TgTThue"))) ?? inv.Lines.Sum(l => l.VatAmount);
        inv.TotalAmount = (tToan is null ? null : Dec(Text(tToan, "TgTTTBSo"))) ?? inv.TotalBeforeTax + inv.TotalTax;

        // Lines with VAT but no rate summary: compute from the rate (rounded to whole VND).
        if (summary.Count == 0)
            foreach (var l in inv.Lines.Where(l => l.VatAmount == 0 && RatePercent(l.VatRate) is > 0))
                l.VatAmount = Math.Round(l.Amount * RatePercent(l.VatRate)!.Value / 100m, 0, MidpointRounding.AwayFromZero);
        return inv;
    }

    /// <summary>Phân bổ tiền thuế theo tỷ lệ thành tiền; dòng cuối nhận phần chênh lệch làm tròn.</summary>
    private static void Allocate(List<InvoiceLine> lines, decimal tax)
    {
        var total = lines.Sum(l => l.Amount);
        decimal used = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var share = i == lines.Count - 1 || total == 0 ? tax - used : Math.Round(tax * lines[i].Amount / total, 0, MidpointRounding.AwayFromZero);
            lines[i].VatAmount = share;
            used += share;
        }
    }

    /// <summary>Chuẩn hóa thuế suất: "10%", "10", "0.1" → "10%"; giữ nguyên KCT, KKKNT, KHAC:x%.</summary>
    public static string NormalizeRate(string? raw)
    {
        var s = (raw ?? "").Trim().ToUpperInvariant().Replace(" ", "");
        if (s.Length == 0) return "KCT";
        if (s is "KCT" or "KKKNT" || s.StartsWith("KHAC")) return s;
        var num = s.TrimEnd('%');
        if (decimal.TryParse(num, NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
        {
            if (v is > 0 and < 1 && !s.EndsWith('%')) v *= 100;
            return $"{v.ToString("0.##", CultureInfo.InvariantCulture)}%";
        }
        return s;
    }

    public static decimal? RatePercent(string rate)
    {
        var s = rate.StartsWith("KHAC:") ? rate[5..] : rate;
        return s.EndsWith('%') && decimal.TryParse(s.TrimEnd('%'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static XElement? Child(XElement e, string name) => e.Elements().FirstOrDefault(x => x.Name.LocalName == name);

    private static string? Text(XElement e, string name)
    {
        var v = Child(e, name)?.Value.Trim();
        return string.IsNullOrEmpty(v) ? null : v;
    }

    private static decimal? Dec(string? s) =>
        s is not null && decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
}
