using KeToan.Domain.Common;
using KeToan.Domain.Invoices;

namespace KeToan.Tests;

public class EInvoiceXmlTests
{
    /// <summary>
    /// Hóa đơn mẫu tự tạo theo cấu trúc thẻ của QĐ 1450/QĐ-TCT (không phải hóa đơn thật):
    /// 2 dòng 10% + 1 dòng 8% + 1 dòng chiết khấu + 1 dòng ghi chú, có namespace và thông điệp bọc ngoài.
    /// </summary>
    public static string Sample(string seller = "0312345678", string buyer = "0109999999", string number = "1234", string series = "C26TAA") => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <TDiep xmlns="urn:sample">
          <DLieu>
            <HDon>
              <DLHDon Id="data">
                <TTChung>
                  <PBan>2.1.0</PBan><THDon>Hóa đơn giá trị gia tăng</THDon><KHMSHDon>1</KHMSHDon><KHHDon>{series}</KHHDon>
                  <SHDon>{number}</SHDon><NLap>2026-11-15</NLap><DVTTe>VND</DVTTe><TGia>1</TGia><HTTToan>Chuyển khoản</HTTToan>
                </TTChung>
                <NDHDon>
                  <NBan><Ten>Công ty TNHH Dịch vụ Đám mây Mẫu</Ten><MST>{seller}</MST><DChi>Quận 1, TP HCM</DChi></NBan>
                  <NMua><Ten>Công ty TNHH Game Mẫu</Ten><MST>{buyer}</MST><DChi>Hà Nội</DChi></NMua>
                  <DSHHDVu>
                    <HHDVu><TChat>1</TChat><STT>1</STT><THHDVu>Thuê máy chủ tháng 11</THHDVu><DVTinh>Tháng</DVTinh><SLuong>1</SLuong><DGia>3000000</DGia><ThTien>3000000</ThTien><TSuat>10%</TSuat></HHDVu>
                    <HHDVu><TChat>1</TChat><STT>2</STT><THHDVu>Băng thông</THHDVu><SLuong>2</SLuong><DGia>1000000</DGia><ThTien>2000000</ThTien><TSuat>10%</TSuat></HHDVu>
                    <HHDVu><TChat>3</TChat><STT>3</STT><THHDVu>Chiết khấu thương mại</THHDVu><ThTien>500000</ThTien><TSuat>10%</TSuat></HHDVu>
                    <HHDVu><TChat>1</TChat><STT>4</STT><THHDVu>Phần mềm bản quyền</THHDVu><SLuong>1</SLuong><DGia>1000000</DGia><ThTien>1000000</ThTien><TSuat>8%</TSuat></HHDVu>
                    <HHDVu><TChat>4</TChat><STT>5</STT><THHDVu>Ghi chú: giảm thuế theo NQ 204/2025</THHDVu></HHDVu>
                  </DSHHDVu>
                  <TToan>
                    <THTTLTSuat>
                      <LTSuat><TSuat>10%</TSuat><ThTien>4500000</ThTien><TThue>450000</TThue></LTSuat>
                      <LTSuat><TSuat>8%</TSuat><ThTien>1000000</ThTien><TThue>80000</TThue></LTSuat>
                    </THTTLTSuat>
                    <TgTCThue>5500000</TgTCThue><TgTThue>530000</TgTThue><TgTTTBSo>6030000</TgTTTBSo>
                  </TToan>
                </NDHDon>
              </DLHDon>
              <MCCQT>00ABCDEF1234567890</MCCQT>
            </HDon>
          </DLieu>
        </TDiep>
        """;

    [Fact]
    public void Parses_header_lines_and_tax_by_rate()
    {
        var inv = EInvoiceXml.Parse(Sample());
        Assert.Equal("1", inv.TemplateCode);
        Assert.Equal("C26TAA", inv.Series);
        Assert.Equal("1234", inv.Number);
        Assert.Equal(new DateOnly(2026, 11, 15), inv.IssueDate);
        Assert.Equal("0312345678", inv.SellerTaxCode);
        Assert.Equal("0109999999", inv.BuyerTaxCode);
        Assert.Equal("00ABCDEF1234567890", inv.TaxAuthorityCode);
        Assert.Equal(4, inv.Lines.Count);                 // dòng ghi chú bị bỏ
        Assert.Equal(-500000, inv.Lines[2].Amount);       // chiết khấu mang dấu âm
        Assert.Equal(5500000, inv.TotalBeforeTax);
        Assert.Equal(530000, inv.TotalTax);
        Assert.Equal(6030000, inv.TotalAmount);
        var byRate = inv.ByRate().ToDictionary(r => r.Rate);
        Assert.Equal((4500000m, 450000m), (byRate["10%"].Amount, byRate["10%"].Tax));
        Assert.Equal((1000000m, 80000m), (byRate["8%"].Amount, byRate["8%"].Tax));
    }

    [Theory]
    [InlineData("10%", "10%")]
    [InlineData("10", "10%")]
    [InlineData("0.08", "8%")]
    [InlineData(" kct ", "KCT")]
    [InlineData("KHAC:3.5%", "KHAC:3.5%")]
    [InlineData(null, "KCT")]
    public void Normalizes_vat_rates(string? raw, string expected) => Assert.Equal(expected, EInvoiceXml.NormalizeRate(raw));

    [Fact]
    public void Rejects_non_invoice_xml()
    {
        Assert.Throws<DomainException>(() => EInvoiceXml.Parse("<root/>"));
        Assert.Throws<DomainException>(() => EInvoiceXml.Parse("not xml"));
    }
}
