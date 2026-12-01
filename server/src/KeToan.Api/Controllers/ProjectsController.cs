using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record ProjectInput(string Code, string Name, string? Kind, Guid? CustomerId, DateOnly? StartDate, DateOnly? EndDate, decimal? Budget, ProjectStatus Status, string? Note);

[ApiController]
[Route("api/projects")]
public class ProjectsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<List<Project>> List(CancellationToken ct) => db.Projects.AsNoTracking().OrderBy(p => p.Code).ToListAsync(ct);

    [HttpPost]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Project> Create(ProjectInput i, CancellationToken ct)
    {
        var p = new Project { Code = "", Name = "" };
        await ApplyAsync(p, i, ct);
        db.Projects.Add(p);
        await db.SaveChangesAsync(ct);
        return p;
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Project> Update(Guid id, ProjectInput i, CancellationToken ct)
    {
        var p = await db.Projects.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy dự án.", "not_found");
        await ApplyAsync(p, i, ct);
        await db.SaveChangesAsync(ct);
        return p;
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await db.Projects.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy dự án.", "not_found");
        if (await db.VoucherLines.AnyAsync(l => l.ProjectId == id, ct)) throw new DomainException("Dự án đã có chứng từ, chỉ có thể đóng dự án.");
        db.Projects.Remove(p);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task ApplyAsync(Project p, ProjectInput i, CancellationToken ct)
    {
        var code = i.Code.Trim().ToUpperInvariant();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(i.Name)) throw new DomainException("Cần nhập mã và tên dự án.");
        if (await db.Projects.AnyAsync(x => x.Code == code && x.Id != p.Id, ct)) throw new DomainException($"Mã {code} đã tồn tại.", "duplicate");
        p.Code = code; p.Name = i.Name.Trim(); p.Kind = i.Kind; p.CustomerId = i.CustomerId; p.StartDate = i.StartDate;
        p.EndDate = i.EndDate; p.Budget = i.Budget; p.Status = i.Status; p.Note = i.Note;
    }
}
