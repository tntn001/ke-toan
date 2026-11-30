using KeToan.Domain.Common;

namespace KeToan.Domain.Payroll;

public enum PayrollStatus { Draft = 1, Booked = 2 }

/// <summary>Bảng lương một tháng. Dòng lương chụp lại thông tin hợp đồng và tham số tại thời điểm tính.</summary>
public class PayrollRun : Entity, IAudited, IHasTimestamps
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal StandardDays { get; set; } = 22;     // ngày công chuẩn
    public PayrollStatus Status { get; set; } = PayrollStatus.Draft;
    public Guid? VoucherId { get; set; }
    public string? ParamsJson { get; set; }            // tham số đã dùng (để đối chiếu)
    public string? Note { get; set; }
    public List<PayrollLine> Lines { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class PayrollLine : Entity
{
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public ContractType ContractType { get; set; }
    public PitMethod PitMethod { get; set; }
    public string ExpenseAccount { get; set; } = "6421";
    public string PayableAccount { get; set; } = "334";
    public Guid? PartnerId { get; set; }
    public Guid? ProjectId { get; set; }

    // Đầu vào
    public decimal BaseSalary { get; set; }
    public decimal WorkDays { get; set; }
    public decimal TaxableAllowance { get; set; }
    public decimal NonTaxableAllowance { get; set; }
    public decimal Bonus { get; set; }
    public decimal OtherDeduction { get; set; }         // khấu trừ khác vào lương (tạm ứng...)
    public int Dependents { get; set; }
    public bool SocialInsurance { get; set; }
    public bool Unemployment { get; set; }
    public decimal InsuranceSalary { get; set; }

    // Kết quả
    public decimal Salary { get; set; }                 // lương theo ngày công
    public decimal Gross { get; set; }                  // tổng thu nhập
    public decimal InsuranceBase { get; set; }
    public decimal UnemploymentBase { get; set; }
    public decimal EeSocial { get; set; }
    public decimal EeHealth { get; set; }
    public decimal EeUnemployment { get; set; }
    public decimal ErSocial { get; set; }
    public decimal ErHealth { get; set; }
    public decimal ErUnemployment { get; set; }
    public decimal ErUnionFee { get; set; }
    public decimal TaxableIncome { get; set; }          // thu nhập chịu thuế
    public decimal FamilyDeduction { get; set; }
    public decimal AssessableIncome { get; set; }       // thu nhập tính thuế
    public decimal Pit { get; set; }
    public decimal NetPay { get; set; }
    public string? Warnings { get; set; }

    public decimal EeInsurance => EeSocial + EeHealth + EeUnemployment;
    public decimal ErInsurance => ErSocial + ErHealth + ErUnemployment + ErUnionFee;
}
