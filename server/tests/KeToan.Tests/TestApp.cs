using System.Net.Http.Headers;
using System.Net.Http.Json;
using KeToan.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KeToan.Tests;

/// <summary>
/// Spins up the API against a throwaway PostgreSQL database (KETOAN_TEST_DB or a local default).
/// Each test class gets a fresh database.
/// </summary>
public class TestApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminPassword = "Test12345";
    private readonly string _db = $"ketoan_test_{Guid.NewGuid():N}"[..30];

    private string ConnString =>
        (Environment.GetEnvironmentVariable("KETOAN_TEST_PG") ?? "Host=localhost;Username=ketoan;Password=ketoan_dev")
        + $";Database={_db}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ConnString);
        builder.UseSetting("Jwt:Key", "test-key-0123456789abcdef0123456789abcdef");
        builder.UseSetting("ADMIN_USERNAME", "admin");
        builder.UseSetting("ADMIN_PASSWORD", AdminPassword);
    }

    public async Task InitializeAsync() => await Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }

    public async Task<HttpClient> LoginAsync(string username = "admin", string password = AdminPassword)
    {
        var c = CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { username, password });
        r.EnsureSuccessStatusCode();
        var body = await r.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!["accessToken"].ToString());
        return c;
    }

    public T Db<T>(Func<AppDbContext, T> f)
    {
        using var scope = Services.CreateScope();
        return f(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
