using System.Net;
using System.Net.Http.Json;
using KeToan.Api.Data;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace KeToan.Tests;

public class SeederTests(TestApp app) : IClassFixture<TestApp>
{
    private static IConfiguration Cfg(string user, string pw) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["ADMIN_USERNAME"] = user, ["ADMIN_PASSWORD"] = pw }).Build();

    [Fact]
    public async Task Admin_is_bootstrapped_even_if_dev_user_exists_and_reset_admin_recovers_access()
    {
        app.CreateClient(); // khởi động app, seed admin mặc định
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.ExecuteDeleteAsync();
            db.Users.Add(new User { Username = Seeder.DevUser, FullName = "dev", Role = Role.Admin, PasswordHash = "x" });
            await db.SaveChangesAsync();
            var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
            await Seeder.SeedAsync(scope.ServiceProvider, env, Cfg("Quantri", "Boot12345"), NullLogger.Instance);
        }
        await app.LoginAsync("quantri", "Boot12345");

        // Sai mật khẩu đến khi bị khóa, rồi khôi phục bằng reset-admin.
        var c = app.CreateClient();
        for (var i = 0; i < 10; i++)
            await c.PostAsJsonAsync("/api/auth/login", new { username = "quantri", password = "sai-mat-khau-1" });
        var locked = await c.PostAsJsonAsync("/api/auth/login", new { username = "quantri", password = "Boot12345" });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);

        using (var scope = app.Services.CreateScope())
        {
            await Assert.ThrowsAsync<DomainException>(() => Seeder.ResetAdminAsync(scope.ServiceProvider, Cfg("quantri", "ngan")));
            var msg = await Seeder.ResetAdminAsync(scope.ServiceProvider, Cfg("quantri", "Moi123456"));
            Assert.Contains("đặt lại", msg);
            Assert.StartsWith("Đã tạo", await Seeder.ResetAdminAsync(scope.ServiceProvider, Cfg("admin2", "Moi123456")));
        }
        await app.LoginAsync("quantri", "Moi123456");
        await app.LoginAsync("admin2", "Moi123456");
    }
}
