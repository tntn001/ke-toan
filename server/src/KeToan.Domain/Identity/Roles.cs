namespace KeToan.Domain.Identity;

public enum Role
{
    Admin = 1,            // Quản trị
    ChiefAccountant = 2,  // Kế toán trưởng
    Accountant = 3,       // Kế toán viên
    HR = 4,               // Nhân sự (chỉ lương)
    Viewer = 5,           // Chỉ xem
}

/// <summary>Permission names used as authorization policies.</summary>
public static class Permissions
{
    public const string ManageUsers = "users.manage";
    public const string ViewAudit = "audit.view";
    public const string ViewAccounting = "accounting.view";
    public const string EditAccounting = "accounting.edit";
    public const string PostVouchers = "accounting.post";
    public const string LockPeriods = "accounting.lock";
    public const string ViewPayroll = "payroll.view";
    public const string EditPayroll = "payroll.edit";
    public const string ManageSettings = "settings.manage";

    public static readonly string[] All =
    [
        ManageUsers, ViewAudit, ViewAccounting, EditAccounting, PostVouchers,
        LockPeriods, ViewPayroll, EditPayroll, ManageSettings,
    ];

    public static IReadOnlySet<string> For(Role role) => role switch
    {
        Role.Admin => All.ToHashSet(),
        Role.ChiefAccountant => new HashSet<string>
        {
            ViewAudit, ViewAccounting, EditAccounting, PostVouchers, LockPeriods,
            ViewPayroll, EditPayroll, ManageSettings,
        },
        Role.Accountant => new HashSet<string> { ViewAccounting, EditAccounting, PostVouchers },
        Role.HR => new HashSet<string> { ViewPayroll, EditPayroll },
        Role.Viewer => new HashSet<string> { ViewAccounting },
        _ => new HashSet<string>(),
    };

    public static string DisplayName(Role role) => role switch
    {
        Role.Admin => "Quản trị",
        Role.ChiefAccountant => "Kế toán trưởng",
        Role.Accountant => "Kế toán viên",
        Role.HR => "Nhân sự",
        Role.Viewer => "Chỉ xem",
        _ => role.ToString(),
    };
}
