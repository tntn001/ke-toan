using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

/// <summary>
/// Seeds accounts from environment variables only (no secrets in source):
///  - Development: user "dev_ketoan" (Admin) with password from SEED_DEV_PASSWORD.
///  - Any environment, empty users table: ADMIN_USERNAME / ADMIN_PASSWORD bootstrap an Admin.
/// </summary>
public static class Seeder
{
    public static async Task SeedAsync(IServiceProvider sp, IHostEnvironment env, IConfiguration config, ILogger log)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher<User>>();

        if (env.IsDevelopment() && config["SEED_DEV_PASSWORD"] is { Length: > 0 } devPw
            && !await db.Users.AnyAsync(u => u.Username == "dev_ketoan"))
        {
            var u = new User { Username = "dev_ketoan", FullName = "Tài khoản phát triển", Role = Role.Admin };
            u.PasswordHash = hasher.HashPassword(u, devPw);
            db.Users.Add(u);
            await db.SaveChangesAsync();
            log.LogInformation("Seeded development user dev_ketoan");
        }

        if (!await db.Users.AnyAsync() && config["ADMIN_USERNAME"] is { Length: > 0 } adminName
            && config["ADMIN_PASSWORD"] is { Length: > 0 } adminPw)
        {
            var u = new User { Username = adminName.Trim().ToLower(), FullName = "Quản trị hệ thống", Role = Role.Admin };
            u.PasswordHash = hasher.HashPassword(u, adminPw);
            db.Users.Add(u);
            await db.SaveChangesAsync();
            log.LogInformation("Bootstrapped admin user {User}", u.Username);
        }
    }
}
