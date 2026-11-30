using KeToan.Api.Accounting;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KeToan.Api.Controllers;

[ApiController]
[Route("api/closing")]
public class ClosingController(ClosingService closing) : ControllerBase
{
    [HttpGet("{year:int}/{month:int}")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<List<VoucherLineInput>> Preview(int year, int month, CancellationToken ct) => closing.PreviewAsync(year, month, ct);

    [HttpPost("{year:int}/{month:int}")]
    [Authorize(Policy = Permissions.PostVouchers)]
    public async Task<object> Close(int year, int month, CancellationToken ct)
    {
        var v = await closing.CloseAsync(year, month, ct);
        return new { v.Id, v.Number };
    }
}
