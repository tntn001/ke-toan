using System.Globalization;
using KeToan.Api.Data;
using KeToan.Api.Infrastructure;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Accounting;

public record VoucherImportResult(int Vouchers, int Lines, decimal Total, List<string> Errors, List<object> Preview, bool Committed);

/// <summary>
/// Nhập chứng từ hàng loạt từ bảng (Excel hoặc Google Sheets). Mỗi dòng là một định khoản; các dòng liên tiếp
/// cùng "Số CT gốc" (hoặc cùng ngày + diễn giải khi để trống) gộp thành một chứng từ. Chứng từ tạo ở trạng thái nháp.
/// </summary>
public class VoucherImport(AppDbContext db, VoucherService vouchers)
{
    public static readonly string[] Required = ["Ngày", "Diễn giải", "TK Nợ", "TK Có", "Số tiền"];

    private static readonly Dictionary<string, VoucherType> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NVK"] = VoucherType.General, ["PT"] = VoucherType.CashReceipt, ["PC"] = VoucherType.CashPayment,
        ["BC"] = VoucherType.BankReceipt, ["BN"] = VoucherType.BankPayment, ["BH"] = VoucherType.Sale, ["MH"] = VoucherType.Purchase,
    };

    public async Task<VoucherImportResult> RunAsync(ExcelImport.Sheet sheet, bool commit, CancellationToken ct)
    {
        var partners = await db.Partners.AsNoTracking().ToDictionaryAsync(p => p.Code.ToUpperInvariant(), p => p.Id, ct);
        var projects = await db.Projects.AsNoTracking().ToDictionaryAsync(p => p.Code.ToUpperInvariant(), p => p.Id, ct);
        var errors = new List<string>();
        var groups = new List<(string Key, int FirstRow, VoucherInput Input)>();

        foreach (var (no, c) in sheet.Rows)
        {
            try
            {
                var date = ParseDate(c.Get("Ngày")) ?? throw new DomainException($"Dòng {no}: ngày \"{c.Get("Ngày")}\" không hợp lệ (dd/mm/yyyy).");
                var desc = c.Get("Diễn giải");
                if (desc.Length == 0) throw new DomainException($"Dòng {no}: thiếu diễn giải.");
                var typeCode = c.Get("Loại");
                var type = typeCode.Length == 0 ? VoucherType.General
                    : Types.TryGetValue(typeCode, out var t) ? t : throw new DomainException($"Dòng {no}: loại \"{typeCode}\" không hợp lệ (NVK, PT, PC, BC, BN, BH, MH).");
                var amount = ExcelImport.Money(c.Get("Số tiền"), no, "Số tiền");
                if (amount <= 0) throw new DomainException($"Dòng {no}: số tiền phải lớn hơn 0.");
                Guid? Partner(string col)
                {
                    var code = c.Get(col).ToUpperInvariant();
                    if (code.Length == 0) return null;
                    return partners.TryGetValue(code, out var id) ? id : throw new DomainException($"Dòng {no}: mã đối tượng {code} chưa có trong danh mục.");
                }
                var pj = c.Get("Mã dự án").ToUpperInvariant();
                Guid? projectId = pj.Length == 0 ? null : projects.TryGetValue(pj, out var j) ? j : throw new DomainException($"Dòng {no}: mã dự án {pj} chưa có trong danh mục.");
                var line = new VoucherLineInput(desc, c.Get("TK Nợ"), c.Get("TK Có"), amount, null, Partner("Mã đối tượng Nợ"), Partner("Mã đối tượng Có"), projectId);

                var source = c.Get("Số CT gốc");
                var key = source.Length > 0 ? $"S:{source}" : $"D:{date:yyyyMMdd}|{type}|{desc}";
                if (groups.Count > 0 && groups[^1].Key == key) groups[^1].Input.Lines.Add(line);
                else groups.Add((key, no, new VoucherInput(type, date, null, desc, null, null, null, null, [line])));
            }
            catch (DomainException e) { errors.Add(e.Message); }
        }

        // Kiểm tra từng chứng từ bằng chính quy tắc ghi sổ (TK tồn tại, TK lá, đối tượng bắt buộc, kỳ khóa) trong một giao dịch.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var g in groups)
        {
            try { await vouchers.CreateAsync(g.Input, ct); }
            catch (DomainException e) { errors.Add($"Chứng từ bắt đầu ở dòng {g.FirstRow}: {e.Message}"); db.ChangeTracker.Clear(); }
        }
        var ok = commit && errors.Count == 0;
        if (ok) await tx.CommitAsync(ct); else await tx.RollbackAsync(ct);
        db.ChangeTracker.Clear();

        var preview = groups.Take(50).Select(g => (object)new
        {
            row = g.FirstRow, type = g.Input.Type, date = g.Input.PostingDate, description = g.Input.Description,
            lines = g.Input.Lines.Count, total = g.Input.Lines.Sum(l => l.Amount),
        }).ToList();
        return new(groups.Count, groups.Sum(g => g.Input.Lines.Count), groups.Sum(g => g.Input.Lines.Sum(l => l.Amount)), errors, preview, ok);
    }

    private static DateOnly? ParseDate(string s)
    {
        string[] formats = ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "d-M-yyyy", "M/d/yyyy"];
        return DateOnly.TryParseExact(s.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }
}
