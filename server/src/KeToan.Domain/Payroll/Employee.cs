using KeToan.Domain.Common;

namespace KeToan.Domain.Payroll;

public enum ContractType
{
    Indefinite = 1,    // HĐLĐ không xác định thời hạn
    Fixed = 2,         // HĐLĐ xác định thời hạn
    Probation = 3,     // thử việc
    Service = 4,       // hợp đồng dịch vụ / cộng tác viên / freelancer
}

public enum PitMethod
{
    Progressive = 1,   // biểu lũy tiến, có giảm trừ gia cảnh (HĐLĐ từ 3 tháng)
    Flat = 2,          // khấu trừ theo tỷ lệ cố định (HĐ dưới 3 tháng, CTV, thử việc)
    None = 3,          // không khấu trừ (có cam kết 08/CK-TNCN hoặc tự quyết toán)
}

/// <summary>Người lao động hoặc cộng tác viên, kèm thông tin hợp đồng hiện hành dùng cho tính lương.</summary>
public class Employee : Entity, IAudited, IHasTimestamps
{
    public required string Code { get; set; }
    public required string FullName { get; set; }
    public string? IdNumber { get; set; }               // CCCD (dùng làm MST cá nhân)
    public string? SocialInsuranceNo { get; set; }      // mã số BHXH
    public DateOnly? BirthDate { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? BankAccount { get; set; }
    public string? BankName { get; set; }
    public string? Position { get; set; }
    public ContractType ContractType { get; set; } = ContractType.Indefinite;
    public string? ContractNo { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }               // ngày hết hạn hợp đồng (trống = không thời hạn) hoặc ngày nghỉ việc
    public decimal BaseSalary { get; set; }              // lương thỏa thuận / tháng (gross) hoặc thù lao CTV
    public decimal? InsuranceSalary { get; set; }        // tiền lương đóng BHXH; trống = lương thỏa thuận
    public decimal TaxableAllowance { get; set; }        // phụ cấp chịu thuế cố định hằng tháng
    public decimal NonTaxableAllowance { get; set; }     // phụ cấp không chịu thuế cố định hằng tháng
    public int Dependents { get; set; }                  // số người phụ thuộc đã đăng ký
    public bool SocialInsurance { get; set; } = true;    // tham gia BHXH, BHYT bắt buộc
    public bool? Unemployment { get; set; }              // tham gia BHTN; trống = tự xác định theo thời hạn hợp đồng
    public PitMethod PitMethod { get; set; } = PitMethod.Progressive;
    public string ExpenseAccount { get; set; } = "6421"; // TK chi phí lương
    public string PayableAccount { get; set; } = "334";  // TK phải trả (334, hoặc 3388/331 cho CTV theo chính sách công ty)
    public Guid? ProjectId { get; set; }
    public Guid? PartnerId { get; set; }                 // đối tượng công nợ tương ứng (tự tạo)
    public bool IsActive { get; set; } = true;
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// BHTN theo Luật Việc làm: HĐLĐ (và hợp đồng có tên gọi khác nhưng có trả lương, quản lý) từ đủ 3 tháng trở lên.
    /// Hợp đồng không thời hạn: có. Xác định thời hạn: có nếu từ 3 tháng. Thử việc: không.
    /// </summary>
    public bool UnemploymentApplies()
    {
        if (Unemployment is { } forced) return forced;
        if (!SocialInsurance || ContractType == ContractType.Probation) return false;
        if (EndDate is null) return ContractType == ContractType.Indefinite;
        return StartDate.AddMonths(3) <= EndDate.Value.AddDays(1);
    }

    public bool WorksIn(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return IsActive && StartDate <= last && (EndDate is null || EndDate >= first);
    }
}
