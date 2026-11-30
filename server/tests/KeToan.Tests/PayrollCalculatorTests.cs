using KeToan.Domain.Payroll;

namespace KeToan.Tests;

public class PayrollCalculatorTests
{
    private static readonly List<PitBracket> New5 =
    [
        new() { EffectiveFrom = new(2026, 1, 1), Level = 1, UpTo = 10_000_000, Rate = 5 },
        new() { EffectiveFrom = new(2026, 1, 1), Level = 2, UpTo = 30_000_000, Rate = 10 },
        new() { EffectiveFrom = new(2026, 1, 1), Level = 3, UpTo = 60_000_000, Rate = 20 },
        new() { EffectiveFrom = new(2026, 1, 1), Level = 4, UpTo = 100_000_000, Rate = 30 },
        new() { EffectiveFrom = new(2026, 1, 1), Level = 5, UpTo = null, Rate = 35 },
    ];

    private static List<LegalParameter> Params(decimal baseSalary = 2_340_000) =>
    [
        P(ParamKeys.BaseSalary, baseSalary), P("MIN_WAGE_R1", 5_310_000), P(ParamKeys.InsuranceCapMultiple, 20), P(ParamKeys.UnemploymentCapMultiple, 20),
        P(ParamKeys.EeSocial, 8), P(ParamKeys.EeHealth, 1.5m), P(ParamKeys.EeUnemployment, 1), P(ParamKeys.ErSocial, 17.5m), P(ParamKeys.ErHealth, 3),
        P(ParamKeys.ErUnemployment, 1), P(ParamKeys.ErUnionFee, 2), P(ParamKeys.MinUnpaidDaysNoInsurance, 14), P(ParamKeys.PitSelfDeduction, 15_500_000),
        P(ParamKeys.PitDependentDeduction, 6_200_000), P(ParamKeys.PitFlatRate, 10), P(ParamKeys.PitFlatThreshold, 2_000_000),
    ];

    private static LegalParameter P(string k, decimal v) => new() { Key = k, EffectiveFrom = new(2026, 1, 1), Value = v };
    private static ParamSet Set(decimal baseSalary = 2_340_000) => ParamSet.Resolve(Params(baseSalary), New5, new(2026, 11, 30));

    private static PayrollLine Line(decimal salary, decimal work = 22, PitMethod pit = PitMethod.Progressive, bool ins = true, bool bhtn = true, int deps = 0) => new()
    {
        BaseSalary = salary, InsuranceSalary = salary, WorkDays = work, PitMethod = pit, SocialInsurance = ins, Unemployment = bhtn, Dependents = deps,
        ContractType = pit == PitMethod.Flat ? ContractType.Service : ContractType.Indefinite,
    };

    [Fact]
    public void Employee_20m_no_dependents()
    {
        var l = Line(20_000_000);
        PayrollCalculator.Calculate(l, 22, 1, Set());
        Assert.Equal(1_600_000, l.EeSocial);
        Assert.Equal(300_000, l.EeHealth);
        Assert.Equal(200_000, l.EeUnemployment);
        Assert.Equal(2_400_000, l.AssessableIncome);   // 20tr − 2,1tr − 15,5tr
        Assert.Equal(120_000, l.Pit);
        Assert.Equal(17_780_000, l.NetPay);
        Assert.Equal(3_500_000, l.ErSocial);
        Assert.Equal(600_000, l.ErHealth);
        Assert.Equal(200_000, l.ErUnemployment);
        Assert.Equal(400_000, l.ErUnionFee);
    }

    [Fact]
    public void High_salary_hits_insurance_caps_and_upper_brackets()
    {
        var l = Line(100_000_000);
        PayrollCalculator.Calculate(l, 22, 1, Set());
        Assert.Equal(46_800_000, l.InsuranceBase);      // 20 × 2.340.000
        Assert.Equal(100_000_000, l.UnemploymentBase);  // dưới trần 20 × 5.310.000
        Assert.Equal(5_446_000, l.EeInsurance);
        Assert.Equal(79_054_000, l.AssessableIncome);
        Assert.Equal(14_216_200, l.Pit);                // 0,5 + 2 + 6 + 30% × 19,054 triệu
        // Lương cơ sở mới 2.530.000 → trần 50,6 triệu.
        var l2 = Line(100_000_000);
        PayrollCalculator.Calculate(l2, 22, 1, Set(2_530_000));
        Assert.Equal(50_600_000, l2.InsuranceBase);
    }

    [Fact]
    public void Dependents_reduce_tax_to_zero()
    {
        var l = Line(25_000_000, deps: 2);
        PayrollCalculator.Calculate(l, 22, 1, Set());
        Assert.Equal(0, l.AssessableIncome);            // 25 − 2,625 − 15,5 − 12,4 < 0
        Assert.Equal(0, l.Pit);
    }

    [Fact]
    public void Contractor_flat_withholding_threshold()
    {
        var l = Line(5_000_000, pit: PitMethod.Flat, ins: false, bhtn: false);
        PayrollCalculator.Calculate(l, 22, 1, Set());
        Assert.Equal(0, l.EeInsurance);
        Assert.Equal(500_000, l.Pit);
        var small = Line(1_500_000, pit: PitMethod.Flat, ins: false, bhtn: false);
        PayrollCalculator.Calculate(small, 22, 1, Set());
        Assert.Equal(0, small.Pit);
    }

    [Fact]
    public void Contractor_with_social_insurance_but_no_unemployment()
    {
        var l = Line(8_000_000, pit: PitMethod.Flat, ins: true, bhtn: false);
        PayrollCalculator.Calculate(l, 22, 1, Set());
        Assert.Equal(640_000, l.EeSocial);
        Assert.Equal(0, l.EeUnemployment);
        Assert.Equal(800_000, l.Pit);                   // 10% trên thu nhập chịu thuế, không trừ BH
    }

    [Fact]
    public void Prorates_and_skips_insurance_when_unpaid_14_days()
    {
        var l = Line(22_000_000, work: 8);
        PayrollCalculator.Calculate(l, 22, 1, Set());
        Assert.Equal(8_000_000, l.Salary);
        Assert.Equal(0, l.EeInsurance);
        Assert.Contains("không đóng", l.Warnings);
    }

    [Theory]
    [InlineData(ContractType.Indefinite, null, true)]
    [InlineData(ContractType.Fixed, "2026-03-31", true)]   // 01/01 → 31/03 = đủ 3 tháng
    [InlineData(ContractType.Fixed, "2026-03-30", false)]
    [InlineData(ContractType.Service, "2026-12-31", true)]
    [InlineData(ContractType.Probation, "2026-03-31", false)]
    public void Unemployment_applies_by_contract_length(ContractType type, string? end, bool expected)
    {
        var e = new Employee { Code = "A", FullName = "A", ContractType = type, StartDate = new(2026, 1, 1), EndDate = end is null ? null : DateOnly.Parse(end) };
        Assert.Equal(expected, e.UnemploymentApplies());
    }

    [Fact]
    public void Resolve_picks_latest_effective_value()
    {
        var all = Params();
        all.Add(new LegalParameter { Key = ParamKeys.BaseSalary, EffectiveFrom = new(2026, 7, 1), Value = 2_530_000 });
        Assert.Equal(2_340_000, ParamSet.Resolve(all, New5, new(2026, 6, 30))[ParamKeys.BaseSalary]);
        Assert.Equal(2_530_000, ParamSet.Resolve(all, New5, new(2026, 7, 1))[ParamKeys.BaseSalary]);
    }
}
