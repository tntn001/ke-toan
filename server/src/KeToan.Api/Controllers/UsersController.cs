using KeToan.Api.Auth;
using KeToan.Api.Data;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record CreateUserRequest(string Username, string FullName, string Password, Role Role);
public record UpdateUserRequest(string FullName, Role Role, bool IsActive);
public record ResetPasswordRequest(string NewPassword);
public record UserRow(Guid Id, string Username, string FullName, Role Role, string RoleName, bool IsActive, DateTimeOffset CreatedAt);

[ApiController]
[Route("api/users")]
[Authorize(Policy = Permissions.ManageUsers)]
public class UsersController(AppDbContext db, IPasswordHasher<User> hasher, ICurrentUser current) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<UserRow>> List(CancellationToken ct) =>
        (await db.Users.OrderBy(u => u.Username).ToListAsync(ct)).Select(ToRow);

    [HttpPost]
    public async Task<ActionResult<UserRow>> Create(CreateUserRequest req, CancellationToken ct)
    {
        var username = req.Username.Trim().ToLower();
        if (username.Length < 3) throw new DomainException("Tên đăng nhập tối thiểu 3 ký tự.");
        if (await db.Users.AnyAsync(u => u.Username == username, ct))
            throw new DomainException("Tên đăng nhập đã tồn tại.", "duplicate");
        PasswordPolicy.Validate(req.Password);
        var user = new User { Username = username, FullName = req.FullName.Trim(), Role = req.Role };
        user.PasswordHash = hasher.HashPassword(user, req.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return ToRow(user);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserRow>> Update(Guid id, UpdateUserRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy người dùng.", "not_found");
        if (id == current.UserId && (req.Role != Role.Admin || !req.IsActive))
            throw new DomainException("Không thể tự hạ quyền hoặc khóa tài khoản của chính mình.");
        user.FullName = req.FullName.Trim();
        user.Role = req.Role;
        user.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return ToRow(user);
    }

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy người dùng.", "not_found");
        PasswordPolicy.Validate(req.NewPassword);
        user.PasswordHash = hasher.HashPassword(user, req.NewPassword);
        user.LockoutEnd = null;
        user.FailedLoginCount = 0;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static UserRow ToRow(User u) => new(u.Id, u.Username, u.FullName, u.Role, Permissions.DisplayName(u.Role), u.IsActive, u.CreatedAt);
}
