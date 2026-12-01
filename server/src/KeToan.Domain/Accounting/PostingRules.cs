using KeToan.Domain.Common;

namespace KeToan.Domain.Accounting;

/// <summary>Kiểm tra hợp lệ chứng từ trước khi ghi sổ. Thuần logic, không truy cập DB.</summary>
public static class PostingRules
{
    public static void Validate(Voucher v, IReadOnlyDictionary<string, Account> accounts, Func<DateOnly, bool> isLocked)
    {
        if (string.IsNullOrWhiteSpace(v.Description)) throw new DomainException("Chứng từ phải có diễn giải.");
        if (v.Lines.Count == 0) throw new DomainException("Chứng từ chưa có dòng hạch toán.");
        if (isLocked(v.PostingDate))
            throw new DomainException($"Kỳ {v.PostingDate:MM/yyyy} đã khóa sổ, không thể ghi sổ hoặc sửa chứng từ.", "period_locked");
        if (v.Currency != "VND" && v.ExchangeRate <= 0) throw new DomainException("Tỷ giá phải lớn hơn 0.");

        foreach (var l in v.Lines)
        {
            var where = $"Dòng {l.LineNo}";
            if (l.Amount <= 0) throw new DomainException($"{where}: số tiền phải lớn hơn 0.");
            if (decimal.Round(l.Amount, 0) != l.Amount) throw new DomainException($"{where}: số tiền VND không có phần lẻ.");
            if (l.DebitAccount == l.CreditAccount) throw new DomainException($"{where}: TK Nợ và TK Có trùng nhau.");
            CheckAccount(accounts, l.DebitAccount, where, "Nợ", l.DebitPartnerId);
            CheckAccount(accounts, l.CreditAccount, where, "Có", l.CreditPartnerId);
        }
    }

    private static void CheckAccount(IReadOnlyDictionary<string, Account> accounts, string code, string where, string side, Guid? partner)
    {
        if (!accounts.TryGetValue(code, out var a)) throw new DomainException($"{where}: TK {side} {code} không tồn tại.");
        if (!a.IsActive) throw new DomainException($"{where}: TK {code} đã ngừng sử dụng.");
        if (a.HasChildren) throw new DomainException($"{where}: TK {code} có tài khoản chi tiết, hãy hạch toán vào tài khoản chi tiết.");
        if (a.TrackPartner && partner is null) throw new DomainException($"{where}: TK {code} theo dõi theo đối tượng, cần chọn đối tượng bên {side}.");
    }

    /// <summary>Làm tròn VND (0 chữ số, làm tròn nửa lên xa 0).</summary>
    public static decimal RoundVnd(decimal v) => decimal.Round(v, 0, MidpointRounding.AwayFromZero);
}
