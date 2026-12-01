using KeToan.Domain.Ocr;

namespace KeToan.Tests;

public class InvoiceTextParserTests
{
    private const string Sample = """
        HÓA ĐƠN GIÁ TRỊ GIA TĂNG
        (VAT INVOICE)
        Ký hiệu (Serial): 1C26TAA
        Số (No.): 00001234
        Ngày (Date) 15 tháng (month) 11 năm (year) 2026
        Mã của CQT: 00A1B2C3D4E5F6
        Đơn vị bán hàng (Seller): CÔNG TY TNHH DỊCH VỤ ĐÁM MÂY MẪU
        Mã số thuế (Tax code): 0312 345 678
        Địa chỉ (Address): 1 Đường Mẫu, Quận 1, TP Hồ Chí Minh
        Số tài khoản: 123456789
        Tên đơn vị (Company): CÔNG TY TNHH KHÁCH HÀNG
        Mã số thuế (Tax code): 0399999999
        STT Tên hàng hóa, dịch vụ ĐVT Số lượng Đơn giá Thành tiền
        1 Thuê máy chủ tháng 11 Tháng 1 4.500.000 4.500.000
        Cộng tiền hàng (Total amount): 4.500.000
        Thuế suất GTGT (VAT rate): 10% Tiền thuế GTGT (VAT amount): 450.000
        Tổng cộng tiền thanh toán (Total payment): 4.950.000
        Số tiền viết bằng chữ: Bốn triệu chín trăm năm mươi nghìn đồng.
        """;

    [Fact]
    public void Reads_standard_layout()
    {
        var f = InvoiceTextParser.Parse(Sample, "0399999999");
        Assert.Equal("1", f.TemplateCode);
        Assert.Equal("C26TAA", f.Series);
        Assert.Equal("1234", f.Number);
        Assert.Equal(new DateOnly(2026, 11, 15), f.IssueDate);
        Assert.Equal("0312345678", f.SellerTaxCode);
        Assert.Equal("0399999999", f.BuyerTaxCode);
        Assert.Equal("CÔNG TY TNHH DỊCH VỤ ĐÁM MÂY MẪU", f.SellerName);
        Assert.Equal(4_500_000m, f.TotalBeforeTax);
        Assert.Equal("10%", f.VatRate);
        Assert.Equal(450_000m, f.VatAmount);
        Assert.Equal(4_950_000m, f.TotalAmount);
        Assert.Empty(f.Warnings);
    }

    [Fact]
    public void Buyer_listed_first_and_missing_total_is_derived()
    {
        var text = "Ký hiệu: C26TBB\nSố: 7\nNgày 02/03/2026\nMST: 0399999999\nMST: 0388888888-001\nCộng tiền hàng: 1,000,000\nThuế suất: 8%\nTiền thuế GTGT: 80,000";
        var f = InvoiceTextParser.Parse(text, "0399999999");
        Assert.Null(f.TemplateCode);
        Assert.Equal("C26TBB", f.Series);
        Assert.Equal("0388888888-001", f.SellerTaxCode);
        Assert.Equal(new DateOnly(2026, 3, 2), f.IssueDate);
        Assert.Equal(1_080_000m, f.TotalAmount);
        Assert.Equal("8%", f.VatRate);
    }

    [Fact]
    public void Flags_inconsistent_amounts_and_missing_fields()
    {
        var f = InvoiceTextParser.Parse("Cộng tiền hàng: 1.000.000\nThuế suất GTGT: 10%\nTiền thuế GTGT: 90.000\nTổng cộng tiền thanh toán: 1.200.000", "0399999999");
        Assert.Contains(f.Warnings, w => w.Contains("khác tổng thanh toán"));
        Assert.Contains(f.Warnings, w => w.Contains("khác thuế suất"));
        Assert.Contains(f.Warnings, w => w.StartsWith("Không nhận dạng được"));
    }

    [Theory]
    [InlineData("1.234.567", 1234567)]
    [InlineData("1,234,567", 1234567)]
    [InlineData("1.234.567,5", 1234567.5)]
    [InlineData("1 234 567", 1234567)]
    [InlineData("12,5", 12.5)]
    public void Parses_vietnamese_amounts(string s, double expected) => Assert.Equal((decimal)expected, InvoiceTextParser.ParseAmount(s));
}
