using KeToan.Domain.Common;

namespace KeToan.Domain.Payroll;

/// <summary>
/// Tham số pháp lý có ngày hiệu lực (lương cơ sở, lương tối thiểu vùng, tỷ lệ bảo hiểm, giảm trừ gia cảnh...).
/// Giá trị áp dụng tại một ngày là dòng có EffectiveFrom lớn nhất nhưng không sau ngày đó.
/// </summary>
public class LegalParameter : Entity, IAudited, IHasTimestamps
{
    public required string Key { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public decimal Value { get; set; }
    public string Source { get; set; } = "";       // văn bản căn cứ
    public bool Verified { get; set; }             // đã đối chiếu văn bản gốc / nguồn tin cậy
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Một bậc của biểu thuế TNCN lũy tiến từng phần (theo tháng).</summary>
public class PitBracket : Entity, IAudited
{
    public DateOnly EffectiveFrom { get; set; }
    public int Level { get; set; }
    public decimal? UpTo { get; set; }             // thu nhập tính thuế/tháng đến mức này; null = không giới hạn
    public decimal Rate { get; set; }              // %, ví dụ 5
    public string Source { get; set; } = "";
    public bool Verified { get; set; }
}

public static class ParamKeys
{
    public const string BaseSalary = "BASE_SALARY";              // lương cơ sở = mức tham chiếu (Luật BHXH 2024)
    public const string MinWage = "MIN_WAGE_R";                  // + số vùng 1..4
    public const string InsuranceCapMultiple = "INS_CAP_MULT";   // trần BHXH, BHYT = hệ số × lương cơ sở
    public const string UnemploymentCapMultiple = "BHTN_CAP_MULT"; // trần BHTN = hệ số × lương tối thiểu vùng
    public const string EeSocial = "EE_BHXH";
    public const string EeHealth = "EE_BHYT";
    public const string EeUnemployment = "EE_BHTN";
    public const string ErSocial = "ER_BHXH";                    // hưu trí–tử tuất + ốm đau–thai sản + TNLĐ–BNN
    public const string ErHealth = "ER_BHYT";
    public const string ErUnemployment = "ER_BHTN";
    public const string ErUnionFee = "ER_KPCD";
    public const string PitSelfDeduction = "PIT_DEDUCT_SELF";
    public const string PitDependentDeduction = "PIT_DEDUCT_DEP";
    public const string PitFlatRate = "PIT_FLAT_RATE";            // khấu trừ cố định với thu nhập không thuộc HĐLĐ từ 3 tháng
    public const string PitFlatThreshold = "PIT_FLAT_THRESHOLD";  // mức thu nhập mỗi lần chi trả bắt đầu khấu trừ
    public const string MinUnpaidDaysNoInsurance = "INS_SKIP_UNPAID_DAYS"; // nghỉ không lương từ chừng này ngày thì không đóng BHXH tháng đó

    public static string MinWageKey(int region) => MinWage + region;
}

/// <summary>Bộ tham số đã giải quyết tại một ngày, dùng cho tính lương.</summary>
public sealed class ParamSet(IReadOnlyDictionary<string, decimal> values, IReadOnlyList<PitBracket> brackets)
{
    public IReadOnlyList<PitBracket> Brackets { get; } = brackets;
    public IReadOnlyDictionary<string, decimal> Values { get; } = values;

    public decimal this[string key] => Values.TryGetValue(key, out var v) ? v
        : throw new DomainException($"Chưa khai báo tham số {key} có hiệu lực tại kỳ tính lương. Bổ sung ở màn hình Tham số pháp lý.");

    /// <summary>Chọn giá trị hiệu lực tại <paramref name="at"/> cho từng khóa, và biểu thuế có hiệu lực gần nhất.</summary>
    public static ParamSet Resolve(IEnumerable<LegalParameter> all, IEnumerable<PitBracket> brackets, DateOnly at)
    {
        var values = all.Where(p => p.EffectiveFrom <= at).GroupBy(p => p.Key)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.EffectiveFrom).First().Value);
        var effective = brackets.Where(b => b.EffectiveFrom <= at).Select(b => b.EffectiveFrom).DefaultIfEmpty().Max();
        var set = brackets.Where(b => b.EffectiveFrom == effective).OrderBy(b => b.Level).ToList();
        return new ParamSet(values, set);
    }
}
