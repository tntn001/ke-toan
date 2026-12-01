using KeToan.Domain.Common;

namespace KeToan.Domain.Invoices;

public enum InvoiceDirection { Purchase = 1, Sale = 2 }

public enum InvoiceStatus
{
    New = 1,        // mới nhập, chưa hạch toán
    Booked = 2,     // đã lập chứng từ
    Excluded = 3,   // không hạch toán (hóa đơn trùng, sai, không thuộc doanh nghiệp...)
}

/// <summary>
/// Hóa đơn điện tử (đầu vào hoặc đầu ra). Lưu nguyên file XML để đối chiếu; số liệu dùng cho bảng kê thuế GTGT.
/// </summary>
public class Invoice : Entity, IAudited, IHasTimestamps
{
    public InvoiceDirection Direction { get; set; }
    public string? TemplateCode { get; set; }        // KHMSHDon: 1 = HĐ GTGT, 2 = HĐ bán hàng...
    public string Series { get; set; } = "";         // KHHDon, ví dụ C26TAA
    public string Number { get; set; } = "";         // SHDon
    public DateOnly IssueDate { get; set; }          // NLap
    public string? TaxAuthorityCode { get; set; }    // MCCQT – mã của cơ quan thuế
    public string SellerTaxCode { get; set; } = "";
    public string SellerName { get; set; } = "";
    public string? SellerAddress { get; set; }
    public string? BuyerTaxCode { get; set; }
    public string? BuyerName { get; set; }
    public string? BuyerAddress { get; set; }
    public string Currency { get; set; } = "VND";
    public decimal ExchangeRate { get; set; } = 1;
    public decimal TotalBeforeTax { get; set; }
    public decimal TotalTax { get; set; }
    public decimal TotalAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.New;
    public Guid? PartnerId { get; set; }
    public Guid? VoucherId { get; set; }
    public string? FileName { get; set; }
    public string? RawXml { get; set; }
    public string? Note { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Tổng hợp theo thuế suất (phục vụ hạch toán và bảng kê).</summary>
    public IEnumerable<(string Rate, decimal Amount, decimal Tax)> ByRate() =>
        Lines.GroupBy(l => l.VatRate).Select(g => (g.Key, g.Sum(l => l.Amount), g.Sum(l => l.VatAmount)));
}

public class InvoiceLine : Entity
{
    public Guid InvoiceId { get; set; }
    public int LineNo { get; set; }
    public int Kind { get; set; } = 1;               // TChat: 1 hàng hóa/dịch vụ, 2 khuyến mại, 3 chiết khấu, 4 ghi chú
    public string Name { get; set; } = "";
    public string? Unit { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal Amount { get; set; }              // thành tiền chưa thuế (chiết khấu thương mại mang dấu âm)
    public string VatRate { get; set; } = "";        // "10%", "8%", "5%", "0%", "KCT", "KKKNT", "KHAC:x%"
    public decimal VatAmount { get; set; }
}
