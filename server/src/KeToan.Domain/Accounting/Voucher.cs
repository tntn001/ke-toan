using KeToan.Domain.Common;

namespace KeToan.Domain.Accounting;

/// <summary>Loại chứng từ. Mã dùng làm tiền tố số chứng từ.</summary>
public enum VoucherType
{
    General = 1,        // NVK – chứng từ nghiệp vụ khác
    CashReceipt = 2,    // PT – phiếu thu
    CashPayment = 3,    // PC – phiếu chi
    BankReceipt = 4,    // BC – giấy báo Có
    BankPayment = 5,    // BN – giấy báo Nợ
    Sale = 6,           // BH – bán hàng / cung cấp dịch vụ
    Purchase = 7,       // MH – mua hàng / dịch vụ
    Payroll = 8,        // TL – hạch toán lương
    Depreciation = 9,   // KH – khấu hao, phân bổ
    Closing = 10,       // KC – kết chuyển cuối kỳ
    FxRevaluation = 11, // DG – đánh giá lại ngoại tệ
}

public enum VoucherStatus { Draft = 1, Posted = 2 }

public static class VoucherTypes
{
    public static string Prefix(VoucherType t) => t switch
    {
        VoucherType.General => "NVK",
        VoucherType.CashReceipt => "PT",
        VoucherType.CashPayment => "PC",
        VoucherType.BankReceipt => "BC",
        VoucherType.BankPayment => "BN",
        VoucherType.Sale => "BH",
        VoucherType.Purchase => "MH",
        VoucherType.Payroll => "TL",
        VoucherType.Depreciation => "KH",
        VoucherType.Closing => "KC",
        VoucherType.FxRevaluation => "DG",
        _ => "CT",
    };

    public static string Name(VoucherType t) => t switch
    {
        VoucherType.General => "Chứng từ nghiệp vụ khác",
        VoucherType.CashReceipt => "Phiếu thu",
        VoucherType.CashPayment => "Phiếu chi",
        VoucherType.BankReceipt => "Báo Có ngân hàng",
        VoucherType.BankPayment => "Báo Nợ ngân hàng",
        VoucherType.Sale => "Bán hàng, dịch vụ",
        VoucherType.Purchase => "Mua hàng, dịch vụ",
        VoucherType.Payroll => "Hạch toán lương",
        VoucherType.Depreciation => "Khấu hao, phân bổ",
        VoucherType.Closing => "Kết chuyển cuối kỳ",
        VoucherType.FxRevaluation => "Đánh giá lại ngoại tệ",
        _ => t.ToString(),
    };
}

/// <summary>
/// Chứng từ kế toán. Mỗi dòng là một cặp Nợ/Có cùng số tiền, nên chứng từ luôn cân.
/// Sổ sách và báo cáo đều là truy vấn trên các dòng của chứng từ đã ghi sổ.
/// </summary>
public class Voucher : Entity, IAudited, IHasTimestamps
{
    public VoucherType Type { get; set; }
    public required string Number { get; set; }
    public DateOnly PostingDate { get; set; }            // ngày hạch toán
    public DateOnly DocumentDate { get; set; }           // ngày chứng từ
    public required string Description { get; set; }
    public Guid? PartnerId { get; set; }
    public string? PartnerName { get; set; }             // người nộp / người nhận (in trên phiếu)
    public string Currency { get; set; } = "VND";
    public decimal ExchangeRate { get; set; } = 1;
    public VoucherStatus Status { get; set; } = VoucherStatus.Draft;
    public string? SourceType { get; set; }              // nguồn sinh tự động: "PayrollRun", "Invoice", "Closing"...
    public Guid? SourceId { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public List<VoucherLine> Lines { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public decimal TotalAmount => Lines.Sum(l => l.Amount);
}

public class VoucherLine : Entity
{
    public Guid VoucherId { get; set; }
    public int LineNo { get; set; }
    public required string Description { get; set; }
    public required string DebitAccount { get; set; }
    public required string CreditAccount { get; set; }
    public decimal Amount { get; set; }                  // VND
    public decimal? AmountFc { get; set; }               // nguyên tệ, nếu chứng từ ngoại tệ
    public Guid? DebitPartnerId { get; set; }
    public Guid? CreditPartnerId { get; set; }
    public Guid? ProjectId { get; set; }
}

/// <summary>Số dư đầu kỳ khi bắt đầu dùng phần mềm (chi tiết theo đối tượng, dự án nếu có).</summary>
public class OpeningBalance : Entity, IAudited, IHasTimestamps
{
    public required string AccountCode { get; set; }
    public Guid? PartnerId { get; set; }
    public Guid? ProjectId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal? DebitFc { get; set; }
    public decimal? CreditFc { get; set; }
    public string? Currency { get; set; }                // loại nguyên tệ của số dư nguyên tệ (mặc định USD)
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum PeriodStatus { Open = 1, Locked = 2 }

/// <summary>Kỳ kế toán theo tháng. Kỳ đã khóa: không ghi sổ, sửa, bỏ ghi sổ chứng từ có ngày hạch toán trong kỳ.</summary>
public class FiscalPeriod : IAudited
{
    public int Year { get; set; }
    public int Month { get; set; }
    public PeriodStatus Status { get; set; } = PeriodStatus.Open;
    public DateTimeOffset? LockedAt { get; set; }
    public Guid? LockedBy { get; set; }
}

public class VoucherSequence
{
    public VoucherType Type { get; set; }
    public int Year { get; set; }
    public int Next { get; set; } = 1;
}

/// <summary>Cấu hình chung của đơn vị kế toán (một dòng).</summary>
public class CompanySettings : IAudited
{
    public int Id { get; set; } = 1;
    public string CompanyName { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string Address { get; set; } = "";
    public string? Director { get; set; }
    public string? ChiefAccountant { get; set; }
    public string AccountingRegime { get; set; } = "TT99/2025/TT-BTC";
    public string VatMethod { get; set; } = "KhauTru";         // KhauTru | TrucTiep
    public string VatPeriod { get; set; } = "Quy";             // Quy | Thang
    public string BaseCurrency { get; set; } = "VND";
    public DateOnly StartDate { get; set; } = new(2026, 1, 1); // ngày bắt đầu dùng phần mềm (số dư đầu kỳ tính tại ngày này)
    public int MinWageRegion { get; set; } = 1;                // vùng lương tối thiểu
}
