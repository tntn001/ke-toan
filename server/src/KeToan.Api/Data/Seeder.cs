using KeToan.Api.Auth;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

/// <summary>
/// Seeds accounts from environment variables only (no secrets in source):
///  - Any environment, no real user yet (dev_ketoan does not count): ADMIN_USERNAME / ADMIN_PASSWORD bootstrap an Admin.
///  - Development: user "dev_ketoan" (Admin) with password from SEED_DEV_PASSWORD.
///  - Command "reset-admin": create the admin or reset its password, role, lockout (recovery when locked out).
/// </summary>
public static class Seeder
{
    public const string DevUser = "dev_ketoan";

    public static async Task SeedAsync(IServiceProvider sp, IHostEnvironment env, IConfiguration config, ILogger log)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher<User>>();
        var adminName = config["ADMIN_USERNAME"]?.Trim().ToLowerInvariant();
        var adminPw = config["ADMIN_PASSWORD"];

        // Admin first: a dev_ketoan seeded earlier must not block the real admin.
        if (!await db.Users.AnyAsync(u => u.Username != DevUser))
        {
            if (!string.IsNullOrEmpty(adminName) && !string.IsNullOrEmpty(adminPw))
            {
                var u = new User { Username = adminName, FullName = "Quản trị hệ thống", Role = Role.Admin };
                u.PasswordHash = hasher.HashPassword(u, adminPw);
                db.Users.Add(u);
                await db.SaveChangesAsync();
                log.LogInformation("Đã tạo tài khoản quản trị đầu tiên: {User}", u.Username);
            }
            else
                log.LogWarning("Chưa có tài khoản người dùng nào. Đặt ADMIN_USERNAME và ADMIN_PASSWORD rồi khởi động lại, " +
                               "hoặc chạy lệnh: dotnet KeToan.Api.dll reset-admin");
        }
        else if (!string.IsNullOrEmpty(adminPw))
            log.LogInformation("Đã có người dùng nên bỏ qua ADMIN_USERNAME/ADMIN_PASSWORD. Muốn đặt lại mật khẩu quản trị: dotnet KeToan.Api.dll reset-admin");

        if (env.IsDevelopment() && config["SEED_DEV_PASSWORD"] is { Length: > 0 } devPw
            && !await db.Users.AnyAsync(u => u.Username == DevUser))
        {
            var u = new User { Username = DevUser, FullName = "Tài khoản phát triển", Role = Role.Admin };
            u.PasswordHash = hasher.HashPassword(u, devPw);
            db.Users.Add(u);
            await db.SaveChangesAsync();
            log.LogInformation("Seeded development user dev_ketoan");
        }
    }

    /// <summary>
    /// Tạo hoặc đặt lại tài khoản quản trị theo ADMIN_USERNAME / ADMIN_PASSWORD: mật khẩu mới, vai trò Quản trị,
    /// kích hoạt, mở khóa đăng nhập. Trả về thông báo kết quả.
    /// </summary>
    public static async Task<string> ResetAdminAsync(IServiceProvider sp, IConfiguration config)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher<User>>();
        var name = config["ADMIN_USERNAME"]?.Trim().ToLowerInvariant();
        var pw = config["ADMIN_PASSWORD"] ?? "";
        if (string.IsNullOrEmpty(name) || name.Length < 3) throw new DomainException("Thiếu ADMIN_USERNAME (tối thiểu 3 ký tự).");
        PasswordPolicy.Validate(pw);

        var u = await db.Users.FirstOrDefaultAsync(x => x.Username == name);
        var created = u is null;
        if (u is null)
        {
            u = new User { Username = name, FullName = "Quản trị hệ thống", Role = Role.Admin };
            db.Users.Add(u);
        }
        u.PasswordHash = hasher.HashPassword(u, pw);
        u.Role = Role.Admin;
        u.IsActive = true;
        u.FailedLoginCount = 0;
        u.LockoutEnd = null;
        await db.SaveChangesAsync();
        return created ? $"Đã tạo tài khoản quản trị '{name}'." : $"Đã đặt lại mật khẩu, mở khóa và cấp quyền quản trị cho '{name}'.";
    }
}
