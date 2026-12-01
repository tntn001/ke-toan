using KeToan.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KeToan.Api.Controllers;

[ApiController]
[Route("api/health")]
[AllowAnonymous]
public class HealthController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<object> Get(CancellationToken ct) =>
        new { status = "ok", database = await db.Database.CanConnectAsync(ct) ? "ok" : "down", version = typeof(HealthController).Assembly.GetName().Version?.ToString() };
}
