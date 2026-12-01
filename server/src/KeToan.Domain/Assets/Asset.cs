using KeToan.Domain.Common;

namespace KeToan.Domain.Assets;

public enum AssetKind
{
    FixedAsset = 1,   // TSCĐ hữu hình/vô hình: khấu hao vào TK hao mòn (214x)
    Prepaid = 2,      // công cụ dụng cụ, chi phí trả trước: phân bổ dần từ TK 242
}

public enum AssetStatus { Active = 1, Disposed = 2 }

/// <summary>
/// Tài sản cố định hoặc khoản chi phí trả trước (CCDC, bản quyền phần mềm, thuê văn phòng trả trước...) phân bổ theo đường thẳng.
/// </summary>
public class Asset : Entity, IAudited, IHasTimestamps
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public AssetKind Kind { get; set; } = AssetKind.FixedAsset;
    public decimal Cost { get; set; }                       // nguyên giá / tổng chi phí cần phân bổ
    public DateOnly StartDate { get; set; }                 // tháng bắt đầu khấu hao/phân bổ (tính tròn tháng)
    public int Months { get; set; }                         // thời gian khấu hao/phân bổ (tháng)
    public decimal OpeningAccumulated { get; set; }         // đã khấu hao/phân bổ trước khi dùng phần mềm
    public int OpeningMonthsUsed { get; set; }              // số tháng đã khấu hao trước khi dùng phần mềm
    public string AssetAccount { get; set; } = "211";       // 211, 213 hoặc 242
    public string? AccumulatedAccount { get; set; } = "2141"; // 214x (chỉ TSCĐ)
    public string ExpenseAccount { get; set; } = "6424";    // TK chi phí nhận khấu hao/phân bổ
    public Guid? ProjectId { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.Active;
    public DateOnly? DisposedDate { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Tài khoản ghi Có khi khấu hao/phân bổ.</summary>
    public string CreditAccount => Kind == AssetKind.FixedAsset ? AccumulatedAccount ?? "2141" : AssetAccount;
}

/// <summary>Số khấu hao/phân bổ đã trích theo tháng (mỗi tài sản một dòng mỗi tháng).</summary>
public class DepreciationEntry : Entity
{
    public Guid AssetId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Amount { get; set; }
    public Guid? VoucherId { get; set; }
}

/// <summary>Khấu hao/phân bổ đường thẳng theo tháng, làm tròn đồng; tháng cuối nhận phần còn lại để tổng bằng nguyên giá.</summary>
public static class Depreciation
{
    /// <summary>Số trích tháng <paramref name="year"/>/<paramref name="month"/> khi đã trích lũy kế <paramref name="accumulated"/> (gồm số đầu kỳ).</summary>
    public static decimal ForMonth(Asset a, int year, int month, decimal accumulated)
    {
        if (a.Months <= 0 || a.Cost <= 0) return 0;
        var period = new DateOnly(year, month, 1);
        var start = new DateOnly(a.StartDate.Year, a.StartDate.Month, 1);
        if (period < start) return 0;
        if (a.Status == AssetStatus.Disposed && a.DisposedDate is { } d && period > new DateOnly(d.Year, d.Month, 1)) return 0;
        var remaining = a.Cost - accumulated;
        if (remaining <= 0) return 0;
        var index = (period.Year - start.Year) * 12 + period.Month - start.Month + a.OpeningMonthsUsed; // tháng thứ (0-based)
        if (index >= a.Months) return remaining;              // quá hạn mà còn số dư: trích nốt
        var monthsLeft = a.Months - index;
        if (monthsLeft == 1) return remaining;
        return Math.Min(remaining, decimal.Round(remaining / monthsLeft, 0, MidpointRounding.AwayFromZero));
    }
}
