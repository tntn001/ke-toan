using System.Net;
using System.Net.Http.Json;

namespace KeToan.Tests;

public class AuthTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact]
    public async Task Login_with_bootstrap_admin_succeeds_and_me_returns_permissions()
    {
        var c = await app.LoginAsync();
        var me = await c.GetFromJsonAsync<Dictionary<string, object>>("/api/auth/me");
        Assert.Equal("admin", me!["username"].ToString());
        Assert.Contains("users.manage", me["permissions"].ToString());
    }

    [Fact]
    public async Task Protected_endpoint_requires_token()
    {
        var r = await app.CreateClient().GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_five_times_locks_account()
    {
        var admin = await app.LoginAsync();
        (await admin.PostAsJsonAsync("/api/users", new { username = "lockme", fullName = "Lock", password = "Abc12345", role = "Viewer" })).EnsureSuccessStatusCode();
        var c = app.CreateClient();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/login", new { username = "lockme", password = "bad" })).StatusCode);
        var r = await c.PostAsJsonAsync("/api/auth/login", new { username = "lockme", password = "Abc12345" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        Assert.Contains("locked", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Viewer_cannot_manage_users()
    {
        var admin = await app.LoginAsync();
        (await admin.PostAsJsonAsync("/api/users", new { username = "viewer1", fullName = "V", password = "Abc12345", role = "Viewer" })).EnsureSuccessStatusCode();
        var v = await app.LoginAsync("viewer1", "Abc12345");
        Assert.Equal(HttpStatusCode.Forbidden, (await v.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Weak_password_is_rejected_with_vietnamese_message()
    {
        var admin = await app.LoginAsync();
        var r = await admin.PostAsJsonAsync("/api/users", new { username = "weak", fullName = "W", password = "123", role = "Viewer" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("Mật khẩu", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Refresh_token_rotates()
    {
        var c = app.CreateClient();
        var login = await (await c.PostAsJsonAsync("/api/auth/login", new { username = "admin", password = TestApp.AdminPassword }))
            .Content.ReadFromJsonAsync<Dictionary<string, object>>();
        var rt = login!["refreshToken"].ToString();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rt })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rt })).StatusCode);
    }

    [Fact]
    public async Task User_changes_are_audited_without_password_hash()
    {
        var admin = await app.LoginAsync();
        (await admin.PostAsJsonAsync("/api/users", new { username = "audited", fullName = "A", password = "Abc12345", role = "Viewer" })).EnsureSuccessStatusCode();
        var log = app.Db(db => db.AuditLogs.Where(a => a.Entity == "User" && a.Action == "Created" && a.Username == "admin").ToList());
        Assert.NotEmpty(log);
        Assert.All(log, l => Assert.DoesNotContain("AQAAAA", l.Changes)); // PBKDF2 hash prefix never stored in audit
    }
}
