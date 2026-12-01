using KeToan.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace KeToan.Api.Infrastructure;

/// <summary>Maps <see cref="DomainException"/> to 400/404 JSON { code, message }; anything else to 500 without internals.</summary>
public class ErrorHandler(ILogger<ErrorHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is DomainException de)
        {
            ctx.Response.StatusCode = de.Code == "not_found" ? 404 : de.Code is "duplicate" or "conflict" ? 409 : 400;
            await ctx.Response.WriteAsJsonAsync(new { code = de.Code, message = de.Message }, ct);
            return true;
        }
        log.LogError(ex, "Unhandled error");
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { code = "server_error", message = "Lỗi hệ thống. Vui lòng thử lại hoặc liên hệ quản trị." }, ct);
        return true;
    }
}
