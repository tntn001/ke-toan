using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Invoices;

public record ManualInvoiceLine(string? Name, decimal Amount, string VatRate, decimal VatAmount);
public record ManualInvoiceInput(string? TemplateCode, string? Series, string Number, DateOnly IssueDate, string SellerTaxCode, string? SellerName,
    string? BuyerTaxCode, List<ManualInvoiceLine> Lines, string? FileName);

public record ImportResult(string FileName, bool Ok, Guid? InvoiceId, string Message, List<string> Warnings);

public record BookInvoiceInput(
    DateOnly? PostingDate, string MainAccount, string? CounterAccount, string? VatAccount,
    Guid? ProjectId, string? Description, bool Post = false, Guid? PartnerId = null);

/// <summary>Nhập hóa đơn điện tử từ XML và lập chứng từ hạch toán.</summary>
public class InvoiceService(AppDbContext db, VoucherService vouchers)
{
    public async Task<ImportResult> ImportXmlAsync(string fileName, string xml, InvoiceDirection direction, CancellationToken ct)
    {
        Invoice inv;
        try { inv = EInvoiceXml.Parse(xml); }
        catch (DomainException e) { return new(fileName, false, null, e.Message, []); }

        inv.Direction = direction;
        inv.FileName = fileName;
        inv.RawXml = xml;
        return await SaveAsync(inv, fileName, checkTaxAuthorityCode: true, ct);
    }

    /// <summary>Hóa đơn nhập tay (thường từ kết quả OCR bản in/bản scan). Không có file XML gốc.</summary>
    public async Task<ImportResult> CreateManualAsync(ManualInvoiceInput i, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(i.Number) || string.IsNullOrWhiteSpace(i.SellerTaxCode))
            throw new DomainException("Nhập số hóa đơn và MST người bán.");
        if (i.Lines.Count == 0 || i.Lines.Any(l => string.IsNullOrWhiteSpace(l.VatRate)))
            throw new DomainException("Nhập ít nhất một dòng tiền hàng có thuế suất.");
        var inv = new Invoice
        {
            Direction = InvoiceDirection.Purchase,
            TemplateCode = string.IsNullOrWhiteSpace(i.TemplateCode) ? null : i.TemplateCode.Trim(),
            Series = i.Series?.Trim().ToUpperInvariant() ?? "",
            Number = i.Number.Trim().TrimStart('0') is { Length: > 0 } n ? n : "0",
            IssueDate = i.IssueDate,
            SellerTaxCode = i.SellerTaxCode.Trim(),
            SellerName = i.SellerName?.Trim() ?? "",
            BuyerTaxCode = string.IsNullOrWhiteSpace(i.BuyerTaxCode) ? null : i.BuyerTaxCode.Trim(),
            FileName = i.FileName,
            Lines = i.Lines.Select((l, k) => new InvoiceLine
            {
                LineNo = k + 1, Name = string.IsNullOrWhiteSpace(l.Name) ? "Hàng hóa, dịch vụ" : l.Name.Trim(),
                Amount = PostingRules.RoundVnd(l.Amount), VatRate = EInvoiceXml.NormalizeRate(l.VatRate), VatAmount = PostingRules.RoundVnd(l.VatAmount),
            }).ToList(),
        };
        inv.TotalBeforeTax = inv.Lines.Sum(l => l.Amount);
        inv.TotalTax = inv.Lines.Sum(l => l.VatAmount);
        inv.TotalAmount = inv.TotalBeforeTax + inv.TotalTax;
        var r = await SaveAsync(inv, i.FileName ?? "", checkTaxAuthorityCode: false, ct, "Nhập tay từ bản in/bản scan.");
        if (!r.Ok) throw new DomainException(r.Message, "conflict");
        return r;
    }

    private async Task<ImportResult> SaveAsync(Invoice inv, string fileName, bool checkTaxAuthorityCode, CancellationToken ct, string? prefixNote = null)
    {
        var direction = inv.Direction;
        var warnings = new List<string>();
        var company = await db.CompanySettings.AsNoTracking().FirstAsync(ct);

        var dup = await db.Invoices.AnyAsync(x => x.Direction == direction && x.SellerTaxCode == inv.SellerTaxCode
            && x.TemplateCode == inv.TemplateCode && x.Series == inv.Series && x.Number == inv.Number, ct);
        if (dup) return new(fileName, false, null, $"Hóa đơn {inv.Series} số {inv.Number} của MST {inv.SellerTaxCode} đã có trong phần mềm.", []);

        var ownTax = direction == InvoiceDirection.Purchase ? inv.BuyerTaxCode : inv.SellerTaxCode;
        if (!string.IsNullOrEmpty(company.TaxCode) && ownTax != company.TaxCode)
            warnings.Add($"MST {(direction == InvoiceDirection.Purchase ? "người mua" : "người bán")} trên hóa đơn ({ownTax ?? "trống"}) khác MST công ty ({company.TaxCode}).");
        if (checkTaxAuthorityCode && string.IsNullOrEmpty(inv.TaxAuthorityCode))
            warnings.Add("Hóa đơn không có mã của cơ quan thuế (MCCQT). Kiểm tra lại trên hoadondientu.gdt.gov.vn nếu là hóa đơn có mã.");
        var sumLines = inv.Lines.Sum(l => l.Amount);
        if (Math.Abs(sumLines - inv.TotalBeforeTax) >= 1)
            warnings.Add($"Tổng thành tiền các dòng ({sumLines:N0}) khác tổng tiền chưa thuế ({inv.TotalBeforeTax:N0}).");

        var counterTax = direction == InvoiceDirection.Purchase ? inv.SellerTaxCode : inv.BuyerTaxCode;
        if (!string.IsNullOrEmpty(counterTax))
            inv.PartnerId = await db.Partners.Where(p => p.TaxCode == counterTax).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        var notes = (prefixNote is null ? [] : new List<string> { prefixNote }).Concat(warnings).ToList();
        if (notes.Count > 0) inv.Note = string.Join(" ", notes);

        db.Invoices.Add(inv);
        await db.SaveChangesAsync(ct);
        return new(fileName, true, inv.Id, $"Đã nhập hóa đơn {inv.Series} số {inv.Number}.", warnings);
    }

    /// <summary>
    /// Lập chứng từ: mua vào Nợ TK chi phí/tài sản, Nợ 1331 / Có 331; bán ra Nợ 131 / Có TK doanh thu, Có 33311.
    /// Tạo đối tượng từ MST trên hóa đơn nếu chưa có.
    /// </summary>
    public async Task<Voucher> BookAsync(Guid id, BookInvoiceInput input, CancellationToken ct)
    {
        var inv = await db.Invoices.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct)
                  ?? throw new DomainException("Không tìm thấy hóa đơn.", "not_found");
        if (inv.VoucherId is not null && await db.Vouchers.AnyAsync(v => v.Id == inv.VoucherId, ct))
            throw new DomainException("Hóa đơn đã được hạch toán.", "conflict");
        if (inv.Status == InvoiceStatus.Excluded) throw new DomainException("Hóa đơn đang ở trạng thái không hạch toán.");

        var purchase = inv.Direction == InvoiceDirection.Purchase;
        // Tạo đối tượng và chứng từ trong một giao dịch: lỗi ghi sổ (ví dụ kỳ đã khóa) không để lại đối tượng thừa.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var partnerId = input.PartnerId ?? inv.PartnerId ?? await EnsurePartnerAsync(inv, ct);
        var partner = await db.Partners.FindAsync([partnerId], ct) ?? throw new DomainException("Không tìm thấy đối tượng.");
        // Cùng một MST có thể vừa là nhà cung cấp vừa là khách hàng.
        partner.Kinds |= purchase ? PartnerKind.Supplier : PartnerKind.Customer;
        var counter = input.CounterAccount ?? (purchase ? "331" : "131");
        var vatAcc = input.VatAccount ?? (purchase ? "1331" : "33311");
        var rate = inv.Currency == "VND" ? 1m : inv.ExchangeRate;
        var who = purchase ? inv.SellerName : inv.BuyerName ?? "";
        var desc = string.IsNullOrWhiteSpace(input.Description)
            ? $"{(purchase ? "Mua" : "Bán")} theo HĐ {inv.Series}-{inv.Number} {who}".Trim() : input.Description.Trim();

        if (inv.ByRate().Any(g => g.Amount < 0 || g.Tax < 0))
            throw new DomainException("Hóa đơn có số tiền âm (điều chỉnh giảm), hạch toán thủ công bằng chứng từ.");
        var lines = new List<VoucherLineInput>();
        foreach (var (r, amount, tax) in inv.ByRate())
        {
            var vnd = PostingRules.RoundVnd(amount * rate);
            var taxVnd = PostingRules.RoundVnd(tax * rate);
            if (vnd != 0)
                lines.Add(purchase
                    ? new(desc, input.MainAccount, counter, vnd, null, null, partnerId, input.ProjectId)
                    : new(desc, counter, input.MainAccount, vnd, null, partnerId, null, input.ProjectId));
            if (taxVnd != 0)
                lines.Add(purchase
                    ? new($"Thuế GTGT {r} {desc}", vatAcc, counter, taxVnd, null, null, partnerId, null)
                    : new($"Thuế GTGT {r} {desc}", counter, vatAcc, taxVnd, null, partnerId, null, null));
        }
        if (lines.Count == 0) throw new DomainException("Hóa đơn không có số tiền để hạch toán.");

        var v = await vouchers.CreateAsync(new VoucherInput(
            purchase ? VoucherType.Purchase : VoucherType.Sale, input.PostingDate ?? inv.IssueDate, inv.IssueDate, desc,
            partnerId, who, null, null, lines, input.Post, "Invoice", inv.Id), ct);
        inv.VoucherId = v.Id;
        inv.PartnerId = partnerId;
        inv.Status = InvoiceStatus.Booked;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return v;
    }

    private async Task<Guid> EnsurePartnerAsync(Invoice inv, CancellationToken ct)
    {
        var purchase = inv.Direction == InvoiceDirection.Purchase;
        var tax = purchase ? inv.SellerTaxCode : inv.BuyerTaxCode;
        var name = purchase ? inv.SellerName : inv.BuyerName;
        if (string.IsNullOrEmpty(tax) || string.IsNullOrEmpty(name))
            throw new DomainException("Hóa đơn không có MST/tên đối tác. Chọn đối tượng trước khi hạch toán.");
        var existing = await db.Partners.FirstOrDefaultAsync(p => p.TaxCode == tax, ct);
        if (existing is not null) return existing.Id;
        var p = new Partner
        {
            Code = (purchase ? "NCC-" : "KH-") + tax, Name = name, TaxCode = TaxCodes.IsValidFormat(tax) ? tax : null,
            Kinds = purchase ? PartnerKind.Supplier : PartnerKind.Customer, IsOrganization = tax.Length != 12,
            Address = purchase ? inv.SellerAddress : inv.BuyerAddress,
        };
        db.Partners.Add(p);
        await db.SaveChangesAsync(ct);
        return p.Id;
    }
}
