using KeToan.Api.Infrastructure;
using KeToan.Api.Tax;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KeToan.Api.Controllers;

[ApiController]
[Route("api/vat")]
public class TaxController(VatService vat) : ControllerBase
{
    [HttpGet("{year:int}/{quarter:int}")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<VatQuarterSummary> Summary(int year, int quarter, CancellationToken ct) => vat.SummaryAsync(year, quarter, ct);

    [HttpPost("{year:int}/{quarter:int}/offset")]
    [Authorize(Policy = Permissions.PostVouchers)]
    public async Task<object> Offset(int year, int quarter, CancellationToken ct)
    {
        var v = await vat.OffsetAsync(year, quarter, ct);
        return new { v.Id, v.Number };
    }

    /// <summary>Bảng kê hóa đơn mua vào / bán ra trong quý.</summary>
    [HttpGet("{year:int}/{quarter:int}/invoices.xlsx")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<IActionResult> InvoicesExcel(int year, int quarter, [FromQuery] bool sales = false, CancellationToken ct = default)
    {
        var s = await vat.SummaryAsync(year, quarter, ct);
        var rows = sales ? s.SaleInvoices : s.PurchaseInvoices;
        return ExcelExport.File($"BangKe{(sales ? "BanRa" : "MuaVao")}_Q{quarter}_{year}.xlsx",
            $"BẢNG KÊ HÓA ĐƠN {(sales ? "BÁN RA" : "MUA VÀO")} QUÝ {quarter}/{year}", "Theo hóa đơn đã hạch toán trong quý", rows,
            new ExcelColumn<VatInvoiceRow>("Ngày HĐ", r => r.IssueDate.ToString("dd/MM/yyyy"), Width: 12), new("Ký hiệu", r => r.Series, Width: 10),
            new("Số HĐ", r => r.Number, Width: 12), new(sales ? "Người mua" : "Người bán", r => r.PartnerName, Width: 40), new("MST", r => r.TaxCode, Width: 14),
            new("Thuế suất", r => r.Rate, Width: 9), new("Giá trị chưa thuế", r => r.Amount, true, 16), new("Thuế GTGT", r => r.Tax, true, 14),
            new("Số chứng từ", r => r.VoucherNumber, Width: 14));
    }
}
