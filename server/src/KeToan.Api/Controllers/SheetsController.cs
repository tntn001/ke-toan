using KeToan.Api.Infrastructure;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KeToan.Api.Controllers;

public record SheetRef(string Spreadsheet, string? Range);

/// <summary>Trạng thái kết nối Google Sheets. Xuất báo cáo dùng tham số ?gsheet= trên các API xuất Excel.</summary>
[ApiController]
[Route("api/sheets")]
public class SheetsController(IGoogleSheets sheets) : ControllerBase
{
    [HttpGet("status")]
    [Authorize]
    public SheetsStatus Status() => sheets.Status();
}
