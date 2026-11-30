using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;

namespace KeToan.Api.Infrastructure;

public record ExcelColumn<T>(string Header, Func<T, object?> Value, bool Money = false, double Width = 14);

/// <summary>Xuất bảng ra file .xlsx: tiêu đề báo cáo, dòng phụ đề, header in đậm, định dạng tiền #,##0.</summary>
public static class ExcelExport
{
    public static FileContentResult File<T>(string fileName, string title, string? subtitle, IEnumerable<T> rows, params ExcelColumn<T>[] cols)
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
                cell.Value = XLCellValue.FromObject(cols[i].Value(row));
                if (cols[i].Money) cell.Style.NumberFormat.Format = "#,##0;-#,##0;\"\"";
            }
            r++;
        }
        ws.SheetView.FreezeRows(header);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return new FileContentResult(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
        { FileDownloadName = fileName };
    }
}
