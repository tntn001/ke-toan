using KeToan.Domain.Common;

namespace KeToan.Domain.Accounting;

/// <summary>Tính chất số dư của tài khoản.</summary>
public enum BalanceNature
{
    Debit = 1,   // dư Nợ
    Credit = 2,  // dư Có
    Both = 3,    // lưỡng tính (ví dụ 131, 331, 421): số dư trình bày theo từng đối tượng
    None = 4,    // không có số dư (loại 5–9 sau kết chuyển)
}

/// <summary>Tài khoản kế toán (hệ thống tài khoản theo chế độ kế toán đang áp dụng, có thể mở thêm chi tiết).</summary>
public class Account : IAudited, IHasTimestamps
{
    public required string Code { get; set; }           // "1121", "33311"...
    public required string Name { get; set; }
    public string? ParentCode { get; set; }
    public int Level { get; set; }
    public BalanceNature Nature { get; set; }
    public bool TrackPartner { get; set; }               // theo dõi chi tiết theo đối tượng (khách hàng, NCC, nhân viên)
    public bool TrackProject { get; set; }               // theo dõi theo dự án / vụ việc
    public bool IsForeignCurrency { get; set; }          // tài khoản gốc ngoại tệ (1112, 1122...)
    public bool IsActive { get; set; } = true;
    public bool IsSystem { get; set; }                   // thuộc danh mục chuẩn, không xóa được
    public bool HasChildren { get; set; }                // chỉ hạch toán vào tài khoản không có tài khoản con
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public int Class => Code[0] - '0';                    // Loại tài khoản 0..9
}

[Flags]
public enum PartnerKind
{
    None = 0,
    Customer = 1,     // khách hàng
    Supplier = 2,     // nhà cung cấp
    Employee = 4,     // nhân viên
    Contractor = 8,   // cộng tác viên / freelancer
    Other = 16,
}

/// <summary>Đối tượng: khách hàng, nhà cung cấp, nhân viên, cộng tác viên.</summary>
public class Partner : Entity, IAudited, IHasTimestamps
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public PartnerKind Kinds { get; set; }
    public bool IsOrganization { get; set; } = true;
    public string? TaxCode { get; set; }
    public string? IdNumber { get; set; }                // CCCD (cá nhân)
    public string? Address { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? BankAccount { get; set; }
    public string? BankName { get; set; }
    public string? Country { get; set; } = "VN";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum ProjectStatus { Active = 1, Paused = 2, Closed = 3 }

/// <summary>Dự án / vụ việc: dự án game, hợp đồng hình ảnh... dùng để tập hợp doanh thu, chi phí.</summary>
public class Project : Entity, IAudited, IHasTimestamps
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Kind { get; set; }                    // Game, Hình ảnh, Nội bộ...
    public Guid? CustomerId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal? Budget { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Active;
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
