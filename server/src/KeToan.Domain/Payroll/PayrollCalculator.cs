namespace KeToan.Domain.Payroll;

/// <summary>Tính lương một dòng: lương theo công, bảo hiểm bắt buộc, thuế TNCN, thực lĩnh. Mọi tỷ lệ lấy từ <see cref="ParamSet"/>.</summary>
public static class PayrollCalculator
{
    private static decimal R(decimal v) => decimal.Round(v, 0, MidpointRounding.AwayFromZero);
    private static decimal Pct(decimal amount, decimal percent) => R(amount * percent / 100m);

    public static void Calculate(PayrollLine l, decimal standardDays, int region, ParamSet p)
    {
        var warnings = new List<string>();
        l.Salary = standardDays > 0 ? R(l.BaseSalary * Math.Min(l.WorkDays, standardDays) / standardDays) : 0;
        if (l.WorkDays > standardDays) warnings.Add("Ngày công lớn hơn công chuẩn: phần vượt không tự tính, nhập làm thêm giờ vào Thưởng.");
        l.Gross = l.Salary + l.TaxableAllowance + l.NonTaxableAllowance + l.Bonus;

        // Bảo hiểm bắt buộc
        var unpaid = standardDays - l.WorkDays;
        var skip = p.Values.TryGetValue(ParamKeys.MinUnpaidDaysNoInsurance, out var sd) && sd > 0 && unpaid >= sd;
        if (skip && l.SocialInsurance) warnings.Add($"Nghỉ không lương {unpaid:0.#} ngày (từ {sd:0} ngày): không đóng BHXH, BHYT, BHTN tháng này.");
        if (l.SocialInsurance && !skip)
        {
            var minWage = p[ParamKeys.MinWageKey(region)];
            if (l.InsuranceSalary < minWage && l.ContractType != ContractType.Service)
                warnings.Add($"Tiền lương đóng BHXH thấp hơn lương tối thiểu vùng ({minWage:N0}).");
            l.InsuranceBase = Math.Min(l.InsuranceSalary, p[ParamKeys.InsuranceCapMultiple] * p[ParamKeys.BaseSalary]);
            l.UnemploymentBase = l.Unemployment ? Math.Min(l.InsuranceSalary, p[ParamKeys.UnemploymentCapMultiple] * minWage) : 0;
        }
        else { l.InsuranceBase = 0; l.UnemploymentBase = 0; }

        l.EeSocial = Pct(l.InsuranceBase, p[ParamKeys.EeSocial]);
        l.EeHealth = Pct(l.InsuranceBase, p[ParamKeys.EeHealth]);
        l.EeUnemployment = Pct(l.UnemploymentBase, p[ParamKeys.EeUnemployment]);
        l.ErSocial = Pct(l.InsuranceBase, p[ParamKeys.ErSocial]);
        l.ErHealth = Pct(l.InsuranceBase, p[ParamKeys.ErHealth]);
        l.ErUnemployment = Pct(l.UnemploymentBase, p[ParamKeys.ErUnemployment]);
        l.ErUnionFee = Pct(l.InsuranceBase, p.Values.GetValueOrDefault(ParamKeys.ErUnionFee));

        // Thuế TNCN
        l.TaxableIncome = l.Salary + l.TaxableAllowance + l.Bonus;
        switch (l.PitMethod)
        {
            case PitMethod.Progressive:
                l.FamilyDeduction = p[ParamKeys.PitSelfDeduction] + l.Dependents * p[ParamKeys.PitDependentDeduction];
                l.AssessableIncome = Math.Max(0, l.TaxableIncome - l.EeInsurance - l.FamilyDeduction);
                l.Pit = Progressive(l.AssessableIncome, p.Brackets);
                break;
            case PitMethod.Flat:
                l.FamilyDeduction = 0;
                l.AssessableIncome = l.TaxableIncome >= p[ParamKeys.PitFlatThreshold] ? l.TaxableIncome : 0;
                l.Pit = Pct(l.AssessableIncome, p[ParamKeys.PitFlatRate]);
                break;
            default:
                l.FamilyDeduction = 0; l.AssessableIncome = 0; l.Pit = 0;
                break;
        }

        l.NetPay = l.Gross - l.EeInsurance - l.Pit - l.OtherDeduction;
        if (l.NetPay < 0) warnings.Add("Thực lĩnh âm.");
        l.Warnings = warnings.Count > 0 ? string.Join(" ", warnings) : null;
    }

    /// <summary>Thuế lũy tiến từng phần theo tháng.</summary>
    public static decimal Progressive(decimal assessable, IReadOnlyList<PitBracket> brackets)
    {
        if (assessable <= 0) return 0;
        if (brackets.Count == 0) throw new Common.DomainException("Chưa khai báo biểu thuế TNCN có hiệu lực tại kỳ tính lương.");
        decimal tax = 0, lower = 0;
        foreach (var b in brackets.OrderBy(b => b.Level))
        {
            var upper = b.UpTo ?? decimal.MaxValue;
            if (assessable <= lower) break;
            tax += (Math.Min(assessable, upper) - lower) * b.Rate / 100m;
            lower = upper;
        }
        return R(tax);
    }
}
