using KeToan.Api.Auth;
using KeToan.Api.Data;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace KeToan.Api.Controllers;

public record LoginRequest(string Username, string Password);
public record RefreshRequest(string RefreshToken);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public record UserInfo(Guid Id, string Username, string FullName, string Role, string RoleName, IEnumerable<string> Permissions);
public record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string RefreshToken, UserInfo User);

[ApiController]
[Route("api/auth")]
public class AuthController(
    AppDbContext db, TokenService tokens, IPasswordHasher<User> hasher,
    IOptions<JwtOptions> jwt, TimeProvider clock, ICurrentUser current) : ControllerBase
{
    private const string BadCredentials = "Tên đăng nhập hoặc mật khẩu không đúng.";

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == req.Username.Trim().ToLower(), ct);
        if (user is null || !user.IsActive)
        {
            await LogAsync("LoginFailed", req.Username, null, ct);
            return Unauthorized(new { code = "bad_credentials", message = BadCredentials });
        }
        if (user.LockoutEnd is { } until && until > now)
            return Unauthorized(new { code = "locked", message = $"Tài khoản tạm khóa đến {until.ToOffset(TimeSpan.FromHours(7)):HH:mm dd/MM/yyyy} do đăng nhập sai nhiều lần." });

        var check = hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
        if (check == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= jwt.Value.MaxFailedLogins)
            {
                user.LockoutEnd = now.AddMinutes(jwt.Value.LockoutMinutes);
                user.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync(ct);
            await LogAsync("LoginFailed", user.Username, user.Id, ct);
            return Unauthorized(new { code = "bad_credentials", message = BadCredentials });
        }
        if (check == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, req.Password);
        user.FailedLoginCount = 0;
        user.LockoutEnd = null;

        var resp = await IssueAsync(user, ct);
        await LogAsync("Login", user.Username, user.Id, ct);
        return resp;
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponse>> Refresh(RefreshRequest req, CancellationToken ct)
    {
        var hash = TokenService.Hash(req.RefreshToken);
        var rt = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        var now = clock.GetUtcNow();
        if (rt is null || rt.RevokedAt is not null || rt.ExpiresAt <= now)
            return Unauthorized(new { code = "invalid_refresh", message = "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại." });
        var user = await db.Users.FindAsync([rt.UserId], ct);
        if (user is null || !user.IsActive)
            return Unauthorized(new { code = "invalid_refresh", message = "Tài khoản không còn hoạt động." });
        rt.RevokedAt = now; // rotate
        return await IssueAsync(user, ct);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest req, CancellationToken ct)
    {
        var hash = TokenService.Hash(req.RefreshToken);
        var rt = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (rt is not null && rt.RevokedAt is null)
        {
            rt.RevokedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserInfo>> Me(CancellationToken ct)
    {
        var user = await db.Users.FindAsync([current.UserId], ct);
        return user is null ? Unauthorized() : ToInfo(user);
    }

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([current.UserId], ct);
        if (user is null) return Unauthorized();
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, req.CurrentPassword) == PasswordVerificationResult.Failed)
            return BadRequest(new { code = "bad_password", message = "Mật khẩu hiện tại không đúng." });
        PasswordPolicy.Validate(req.NewPassword);
        user.PasswordHash = hasher.HashPassword(user, req.NewPassword);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    public static UserInfo ToInfo(User u) =>
        new(u.Id, u.Username, u.FullName, u.Role.ToString(), Domain.Identity.Permissions.DisplayName(u.Role), Domain.Identity.Permissions.For(u.Role));

    private async Task<LoginResponse> IssueAsync(User user, CancellationToken ct)
    {
        var (access, expires) = tokens.CreateAccessToken(user);
        var refresh = TokenService.NewRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = TokenService.Hash(refresh),
            CreatedAt = clock.GetUtcNow(),
            ExpiresAt = clock.GetUtcNow().AddDays(jwt.Value.RefreshTokenDays),
        });
        await db.SaveChangesAsync(ct);
        return new LoginResponse(access, expires, refresh, ToInfo(user));
    }

    private async Task LogAsync(string action, string? username, Guid? userId, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            At = clock.GetUtcNow(), Action = action, Entity = "Session",
            Username = username?.Trim().ToLower(), UserId = userId,
            Changes = System.Text.Json.JsonSerializer.Serialize(new { ip = HttpContext.Connection.RemoteIpAddress?.ToString() }),
        });
        await db.SaveChangesAsync(ct);
    }
}
