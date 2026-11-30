using ClosedXML.Excel;
using KeToan.Domain.Common;

namespace KeToan.Api.Infrastructure;

/// <summary>Đọc bảng từ file .xlsx: tìm dòng tiêu đề theo tên cột (không phân biệt hoa thường), trả về các dòng dữ liệu.</summary>
public static class ExcelImport
{
    public record Sheet(List<string> Headers, List<(int RowNo, Dictionary<string, string> Cells)> Rows);

    public static Sheet Read(Stream stream, params string[] requiredHeaders)
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(stream); }
        catch (Exception) { throw new DomainException("Không đọc được file Excel (.xlsx)."); }
        using (wb)
        {
            var ws = wb.Worksheets.First();
            var used = ws.RangeUsed() ?? throw new DomainException("File Excel trống.");
            var lastCol = used.LastColumn().ColumnNumber();
            var lastRow = used.LastRow().RowNumber();
            var grid = Enumerable.Range(1, lastRow).Select(r => Enumerable.Range(1, lastCol).Select(c => ws.Cell(r, c).GetFormattedString()).ToList()).ToList();
            return FromGrid(grid, requiredHeaders);
        }
    }

    /// <summary>
    /// Đọc bảng từ lưới ô (dòng 1 là phần tử 0): dòng tiêu đề là dòng đầu tiên trong 20 dòng chứa đủ cột bắt buộc.
    /// Dùng chung cho file Excel và Google Sheets.
    /// </summary>
    public static Sheet FromGrid(IReadOnlyList<IReadOnlyList<string>> grid, params string[] requiredHeaders)
    {
        if (grid.Count == 0) throw new DomainException("Bảng trống.");
        for (var r = 0; r < Math.Min(20, grid.Count); r++)
        {
            var headers = grid[r].Select(Norm).ToList();
            if (!requiredHeaders.All(h => headers.Contains(Norm(h)))) continue;
            var rows = new List<(int, Dictionary<string, string>)>();
            for (var rr = r + 1; rr < grid.Count; rr++)
            {
                var cells = new Dictionary<string, string>();
                for (var c = 0; c < headers.Count; c++)
                    if (headers[c].Length > 0) cells[headers[c]] = (c < grid[rr].Count ? grid[rr][c] : "").Trim();
                if (cells.Values.All(string.IsNullOrEmpty)) continue;
                rows.Add((rr + 1, cells));
            }
            return new Sheet(headers, rows);
        }
        throw new DomainException($"Không tìm thấy dòng tiêu đề có các cột: {string.Join(", ", requiredHeaders)}.");
    }

    public static string Get(this Dictionary<string, string> row, string header) => row.GetValueOrDefault(Norm(header)) ?? "";

    /// <summary>Số tiền dạng "1.234.567", "1,234,567", "1234567" hoặc trống.</summary>
    public static decimal Money(string s, int rowNo, string col)
    {
        var t = s.Replace(" ", "").Replace(" ", "");
        if (t.Length == 0 || t == "-") return 0;
        t = t.Replace(".", "").Replace(",", "");
        return decimal.TryParse(t, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var v)
            ? v : throw new DomainException($"Dòng {rowNo}, cột {col}: \"{s}\" không phải số tiền.");
    }

    private static string Norm(string s) => s.Trim().ToLowerInvariant();
}
