using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;

namespace KeToan.Api.Infrastructure;

public record ExcelColumn<T>(string Header, Func<T, object?> Value, bool Money = false, double Width = 14);

/// <summary>
/// Xuất bảng báo cáo: mặc định file .xlsx (tiêu đề, phụ đề, header in đậm, định dạng tiền #,##0).
/// Nếu request có <c>?gsheet=&lt;đường dẫn sheet&gt;&amp;tab=&lt;tên tab&gt;</c> thì ghi vào Google Sheets và trả về JSON { url, rows }.
/// </summary>
public static class ExcelExport
{
    public static IActionResult File<T>(string fileName, string title, string? subtitle, IEnumerable<T> rows, params ExcelColumn<T>[] cols)
    {
        var data = rows.Select(r => cols.Select(c => c.Value(r)).ToArray()).ToList();
        return new TableResult(fileName, title, subtitle, cols.Select(c => (c.Header, c.Money, c.Width)).ToArray(), data);
    }

    public static byte[] Xlsx(string title, string? subtitle, (string Header, bool Money, double Width)[] cols, List<object?[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Sheet1");
        ws.Cell(1, 1).Value = title;
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        if (subtitle is not null) ws.Cell(2, 1).Value = subtitle;
        const int header = 4;
        for (var i = 0; i < cols.Length; i++)
        {
            var c = ws.Cell(header, i + 1);
            c.Value = cols[i].Header;
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#E6F4F1");
            ws.Column(i + 1).Width = cols[i].Width;
        }
        var r = header + 1;
        foreach (var row in rows)
        {
            for (var i = 0; i < cols.Length; i++)
            {
                var cell = ws.Cell(r, i + 1);
                cell.Value = XLCellValue.FromObject(row[i]);
                if (cols[i].Money) cell.Style.NumberFormat.Format = "#,##0;-#,##0;\"\"";
            }
            r++;
        }
        ws.SheetView.FreezeRows(header);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Giá trị ô cho Google Sheets: số giữ dạng số, ngày dạng dd/MM/yyyy, còn lại là chuỗi.</summary>
    public static IList<IList<object?>> SheetValues(string title, string? subtitle, string[] headers, List<object?[]> rows)
    {
        var values = new List<IList<object?>> { new object?[] { title }, new object?[] { subtitle ?? "" }, new object?[] { "" }, headers.Cast<object?>().ToList() };
        foreach (var row in rows)
            values.Add(row.Select(v => v switch
            {
                null => (object?)"",
                DateOnly d => d.ToString("dd/MM/yyyy"),
                DateTime d => d.ToString("dd/MM/yyyy"),
                DateTimeOffset d => d.ToString("dd/MM/yyyy HH:mm"),
                decimal or int or long or double => v,
                _ => v.ToString(),
            }).ToList());
        return values;
    }
}

public class TableResult(string fileName, string title, string? subtitle, (string Header, bool Money, double Width)[] cols, List<object?[]> rows) : IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        var http = context.HttpContext;
        var target = http.Request.Query["gsheet"].ToString();
        if (string.IsNullOrWhiteSpace(target))
        {
            await new FileContentResult(ExcelExport.Xlsx(title, subtitle, cols, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
            { FileDownloadName = fileName }.ExecuteResultAsync(context);
            return;
        }
        var sheets = http.RequestServices.GetRequiredService<IGoogleSheets>();
        var tab = SheetIds.TabName(http.Request.Query["tab"], Path.GetFileNameWithoutExtension(fileName));
        var url = await sheets.WriteTabAsync(target, tab, ExcelExport.SheetValues(title, subtitle, cols.Select(c => c.Header).ToArray(), rows), http.RequestAborted);
        await new OkObjectResult(new { url, tab, rows = rows.Count }).ExecuteResultAsync(context);
    }
}
