using KeToan.Api.Data;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using KeToan.Domain.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record LegalParamInput(string Key, DateOnly EffectiveFrom, decimal Value, string Source, bool Verified, string? Note);
public record PitBracketSetInput(DateOnly EffectiveFrom, string Source, bool Verified, List<PitLevelInput> Levels);
public record PitLevelInput(decimal? UpTo, decimal Rate);

/// <summary>Tham số pháp lý có ngày hiệu lực và biểu thuế TNCN.</summary>
[ApiController]
[Route("api/legal-params")]
public class LegalParamsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewPayroll)]
    public async Task<object> List(CancellationToken ct) => new
    {
        parameters = await db.LegalParameters.AsNoTracking().OrderBy(p => p.Key).ThenByDescending(p => p.EffectiveFrom).ToListAsync(ct),
        brackets = (await db.PitBrackets.AsNoTracking().OrderByDescending(b => b.EffectiveFrom).ThenBy(b => b.Level).ToListAsync(ct))
            .GroupBy(b => b.EffectiveFrom).Select(g => new { effectiveFrom = g.Key, source = g.First().Source, verified = g.First().Verified, levels = g.Select(b => new { b.Level, b.UpTo, b.Rate }) }),
    };

    [HttpPost]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<LegalParameter> Create(LegalParamInput i, CancellationToken ct)
    {
        Validate(i);
        if (await db.LegalParameters.AnyAsync(p => p.Key == i.Key && p.EffectiveFrom == i.EffectiveFrom, ct))
            throw new DomainException("Đã có tham số này với cùng ngày hiệu lực. Sửa dòng đó thay vì thêm mới.", "duplicate");
        var p = new LegalParameter { Key = i.Key.Trim(), EffectiveFrom = i.EffectiveFrom, Value = i.Value, Source = i.Source.Trim(), Verified = i.Verified, Note = i.Note };
        db.LegalParameters.Add(p);
        await db.SaveChangesAsync(ct);
        return p;
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<LegalParameter> Update(Guid id, LegalParamInput i, CancellationToken ct)
    {
        Validate(i);
        var p = await db.LegalParameters.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy tham số.", "not_found");
        p.EffectiveFrom = i.EffectiveFrom; p.Value = i.Value; p.Source = i.Source.Trim(); p.Verified = i.Verified; p.Note = i.Note;
        await db.SaveChangesAsync(ct);
        return p;
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await db.LegalParameters.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy tham số.", "not_found");
        db.LegalParameters.Remove(p);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Thêm hoặc thay biểu thuế TNCN có hiệu lực từ một ngày.</summary>
    [HttpPut("pit-brackets")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<IActionResult> ReplaceBrackets(PitBracketSetInput i, CancellationToken ct)
    {
        if (i.Levels.Count == 0) throw new DomainException("Biểu thuế cần ít nhất một bậc.");
        if (i.Levels[^1].UpTo is not null) throw new DomainException("Bậc cuối cùng phải không giới hạn (để trống mức trên).");
        for (var k = 1; k < i.Levels.Count; k++)
            if (i.Levels[k - 1].UpTo is null || (i.Levels[k].UpTo is { } u && u <= i.Levels[k - 1].UpTo)) throw new DomainException("Mức trên các bậc phải tăng dần.");
        if (i.Levels.Any(l => l.Rate is < 0 or > 100)) throw new DomainException("Thuế suất phải từ 0 đến 100%.");
        db.PitBrackets.RemoveRange(db.PitBrackets.Where(b => b.EffectiveFrom == i.EffectiveFrom));
        for (var k = 0; k < i.Levels.Count; k++)
            db.PitBrackets.Add(new PitBracket { EffectiveFrom = i.EffectiveFrom, Level = k + 1, UpTo = i.Levels[k].UpTo, Rate = i.Levels[k].Rate, Source = i.Source, Verified = i.Verified });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static void Validate(LegalParamInput i)
    {
        if (string.IsNullOrWhiteSpace(i.Key)) throw new DomainException("Thiếu mã tham số.");
        if (string.IsNullOrWhiteSpace(i.Source)) throw new DomainException("Cần ghi văn bản căn cứ.");
        if (i.Value < 0) throw new DomainException("Giá trị không được âm.");
    }
}
