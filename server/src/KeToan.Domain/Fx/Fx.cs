using KeToan.Domain.Accounting;
using KeToan.Domain.Common;

namespace KeToan.Domain.Fx;

/// <summary>Tỷ giá ngân hàng theo ngày (ngân hàng công ty giao dịch). Mua: đánh giá tài sản; bán: đánh giá nợ phải trả.</summary>
public class ExchangeRate : Entity, IAudited, IHasTimestamps
{
    public DateOnly Date { get; set; }
    public required string Currency { get; set; }   // USD
    public decimal BuyRate { get; set; }             // tỷ giá mua chuyển khoản
    public decimal SellRate { get; set; }            // tỷ giá bán
    public string? Source { get; set; }              // MBBank, Vietcombank...
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Số dư một khoản mục tiền tệ có gốc ngoại tệ (TK, đối tượng, loại tiền).</summary>
public record FxPosition(string Account, Guid? PartnerId, string Currency, decimal Fc, decimal Vnd)
{
    /// <summary>Tỷ giá ghi sổ bình quân gia quyền: số dư VND / số dư nguyên tệ.</summary>
    public decimal? BookRate => Fc == 0 ? null : Math.Round(Vnd / Fc, 4);
}

/// <summary>Một dòng định khoản sinh ra khi thanh toán ngoại tệ (cặp Nợ/Có, VND và nguyên tệ).</summary>
public record FxLine(string Debit, Guid? DebitPartner, string Credit, Guid? CreditPartner, decimal Amount, decimal AmountFc, string Note);

/// <summary>
/// FcMonetary: khoản mục tiền tệ có gốc ngoại tệ (1122, 131...). VndCash: tiền VND (1111, 1121) – số VND thực nhận/chi theo tỷ giá giao dịch.
/// Other: doanh thu, chi phí, tài sản – nhận số VND của bên kia.
/// </summary>
public enum FxSide { FcMonetary, VndCash, Other }

public static class FxRules
{
    public const string GainAccount = "515";
    public const string LossAccount = "635";
    public const string RevaluationAccount = "413";

    /// <summary>
    /// Khoản mục tiền tệ: TK tiền ngoại tệ (đánh dấu ngoại tệ) hoặc TK công nợ theo dõi đối tượng (131, 331, 141, 3388...).
    /// </summary>
    public static bool IsMonetary(Account a) => a.IsForeignCurrency || a.TrackPartner;

    /// <summary>Phân loại một bên của nghiệp vụ ngoại tệ.</summary>
    public static FxSide Kind(Account a) =>
        IsMonetary(a) ? FxSide.FcMonetary : (a.Code.StartsWith("111") || a.Code.StartsWith("112")) ? FxSide.VndCash : FxSide.Other;

    /// <summary>TK loại 1, 2 là tài sản (giảm khi ghi Có); loại 3, 4 là nợ phải trả, vốn (giảm khi ghi Nợ).</summary>
    public static bool IsAssetSide(string account) => account[0] is '1' or '2';

    /// <summary>
    /// Lập định khoản cho nghiệp vụ ngoại tệ Nợ <paramref name="debit"/> / Có <paramref name="credit"/> số nguyên tệ <paramref name="fc"/>:
    /// - Bên làm giảm khoản mục tiền tệ (Có TK tài sản tiền tệ, Nợ TK nợ phải trả tiền tệ) ghi theo tỷ giá ghi sổ.
    /// - Bên làm tăng khoản mục tiền tệ ghi theo tỷ giá giao dịch thực tế.
    /// - Bên tiền VND (bán/mua ngoại tệ) ghi số VND thực nhận/chi theo tỷ giá giao dịch.
    /// - Bên không phải khoản mục tiền tệ (doanh thu, chi phí, tài sản) ghi bằng số VND của bên kia, không phát sinh chênh lệch.
    /// Chênh lệch giữa hai bên ghi vào 515 (lãi) hoặc 635 (lỗ).
    /// </summary>
    public static List<FxLine> Settle(decimal fc, decimal transactionRate,
        (string Account, Guid? Partner, FxSide Kind, decimal? BookRate) debit,
        (string Account, Guid? Partner, FxSide Kind, decimal? BookRate) credit, string note)
    {
        if (fc <= 0) throw new DomainException("Số nguyên tệ phải lớn hơn 0.");
        if (transactionRate <= 0) throw new DomainException("Tỷ giá giao dịch phải lớn hơn 0.");
        if (debit.Kind == FxSide.VndCash && credit.Kind == FxSide.VndCash) throw new DomainException("Hai bên đều là tiền VND: không phải nghiệp vụ ngoại tệ.");
        var debitDecreases = debit.Kind == FxSide.FcMonetary && !IsAssetSide(debit.Account);
        var creditDecreases = credit.Kind == FxSide.FcMonetary && IsAssetSide(credit.Account);

        decimal Vnd(decimal? rate) => PostingRules.RoundVnd(fc * (rate ?? transactionRate));
        decimal? Side((string Account, Guid? Partner, FxSide Kind, decimal? BookRate) x, bool decreases) =>
            x.Kind == FxSide.Other ? null : Vnd(decreases ? x.BookRate : transactionRate);
        var dVnd = Side(debit, debitDecreases);
        var cVnd = Side(credit, creditDecreases);
        if (debitDecreases && debit.BookRate is null) throw new DomainException($"TK {debit.Account} không còn số dư nguyên tệ để thanh toán.");
        if (creditDecreases && credit.BookRate is null) throw new DomainException($"TK {credit.Account} không còn số dư nguyên tệ để thanh toán.");

        // Bên không phải khoản mục tiền tệ nhận số VND của bên kia.
        var d = dVnd ?? cVnd ?? Vnd(transactionRate);
        var c = cVnd ?? dVnd ?? Vnd(transactionRate);
        var lines = new List<FxLine>();
        if (d == c)
        {
            lines.Add(new(debit.Account, debit.Partner, credit.Account, credit.Partner, d, fc, note));
            return lines;
        }
        if (d > c)
        {
            // Nợ ghi nhiều hơn Có: lãi tỷ giá.
            lines.Add(new(debit.Account, debit.Partner, credit.Account, credit.Partner, c, fc, note));
            lines.Add(new(debit.Account, debit.Partner, GainAccount, null, d - c, 0, "Lãi chênh lệch tỷ giá"));
        }
        else
        {
            lines.Add(new(debit.Account, debit.Partner, credit.Account, credit.Partner, d, fc, note));
            lines.Add(new(LossAccount, null, credit.Account, credit.Partner, c - d, 0, "Lỗ chênh lệch tỷ giá"));
        }
        return lines;
    }

    /// <summary>
    /// Đánh giá lại số dư: tài sản theo tỷ giá mua, nợ phải trả theo tỷ giá bán. Số dư âm (ví dụ khách trả trước trên 131)
    /// là nợ phải trả nên dùng tỷ giá bán. Trả về số VND sau đánh giá và chênh lệch (dương: tăng số dư Nợ).
    /// </summary>
    public static (decimal Rate, decimal Revalued, decimal Diff) Revalue(FxPosition p, decimal buyRate, decimal sellRate)
    {
        // Fc > 0: số dư Nợ (tài sản); Fc < 0: số dư Có (nợ phải trả).
        var rate = p.Fc >= 0 ? buyRate : sellRate;
        var revalued = PostingRules.RoundVnd(p.Fc * rate);
        return (rate, revalued, revalued - p.Vnd);
    }
}
