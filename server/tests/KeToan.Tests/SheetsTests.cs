using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KeToan.Api.Infrastructure;
using KeToan.Domain.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace KeToan.Tests;

public class FakeSheets : IGoogleSheets
{
    public Dictionary<string, IList<IList<object?>>> Written { get; } = [];
    public List<List<string>> Grid { get; set; } = [];
    public SheetsStatus Status() => new(true, "ke-toan@test-project.iam.gserviceaccount.com", null);
    public Task<List<List<string>>> ReadAsync(string spreadsheet, string range, CancellationToken ct) { SheetIds.Parse(spreadsheet); return Task.FromResult(Grid); }
    public Task<string> WriteTabAsync(string spreadsheet, string tab, IList<IList<object?>> values, CancellationToken ct)
    {
        Written[tab] = values;
        return Task.FromResult($"https://docs.google.com/spreadsheets/d/{SheetIds.Parse(spreadsheet)}/edit#gid=1");
    }
}

public class SheetsTestApp : TestApp
{
    public FakeSheets Sheets { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddSingleton<IGoogleSheets>(Sheets));
    }
}

public class SheetsTests(SheetsTestApp app) : IClassFixture<SheetsTestApp>
{
    private const string Url = "https://docs.google.com/spreadsheets/d/1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789/edit#gid=0";

    [Fact]
    public void Real_service_reports_missing_configuration()
    {
        var log = Microsoft.Extensions.Logging.Abstractions.NullLogger<GoogleSheetsService>.Instance;
        var none = new GoogleSheetsService(Microsoft.Extensions.Options.Options.Create(new GoogleOptions()), log).Status();
        Assert.False(none.Configured);
        Assert.Contains("Google__ServiceAccountKeyFile", none.Error);
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "{\"type\":\"authorized_user\"}");
        var wrong = new GoogleSheetsService(Microsoft.Extensions.Options.Options.Create(new GoogleOptions { ServiceAccountKeyFile = path }), log).Status();
        Assert.False(wrong.Configured);
        File.Delete(path);
    }

    [Fact]
    public void Parses_spreadsheet_links()
    {
        Assert.Equal("1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789", SheetIds.Parse(Url));
        Assert.Equal("1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789", SheetIds.Parse(" 1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789 "));
        Assert.Throws<DomainException>(() => SheetIds.Parse("https://example.com/x"));
        Assert.Equal("Sổ 1-2", SheetIds.TabName("Sổ 1/2", "x"));
    }

    [Fact]
    public async Task Exports_report_to_sheet_and_imports_opening_balances()
    {
        var c = await app.LoginAsync();
        Assert.Equal("ke-toan@test-project.iam.gserviceaccount.com", (await c.GetFromJsonAsync<JsonElement>("/api/sheets/status")).GetProperty("serviceAccountEmail").GetString());

        var r = await c.PostAsJsonAsync("/api/vouchers", new
        {
            type = "General", postingDate = "2026-11-10", description = "Góp vốn", post = true,
            lines = new[] { new { description = "x", debitAccount = "1121", creditAccount = "4111", amount = 500_000_000m } },
        });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());

        var res = await c.GetFromJsonAsync<JsonElement>($"/api/reports/trial-balance?from=2026-11-01&to=2026-11-30&excel=true&gsheet={Uri.EscapeDataString(Url)}&tab=CDTK");
        Assert.StartsWith("https://docs.google.com/spreadsheets/d/", res.GetProperty("url").GetString());
        var values = app.Sheets.Written["CDTK"];
        Assert.Equal("BẢNG CÂN ĐỐI TÀI KHOẢN", values[0][0]);
        var row1121 = values.Skip(4).First(v => (string?)v[0] == "1121");
        Assert.Contains(500_000_000m, row1121.OfType<decimal>());

        // Không có gsheet: vẫn trả file Excel.
        var file = await c.GetAsync("/api/reports/trial-balance?from=2026-11-01&to=2026-11-30&excel=true");
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.Content.Headers.ContentType?.MediaType);

        app.Sheets.Grid = [["Số dư đầu kỳ"], [], ["Số hiệu TK", "Mã đối tượng", "Mã dự án", "Dư Nợ", "Dư Có"], ["1111", "", "", "15.000.000", ""], ["9999", "", "", "1", ""]];
        var parsed = await (await c.PostAsJsonAsync("/api/opening-balances/parse-sheet", new { spreadsheet = Url, range = "A1:E100" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15_000_000m, parsed.GetProperty("rows")[0].GetProperty("debit").GetDecimal());
        Assert.Contains("Dòng 5", parsed.GetProperty("errors")[0].GetString());
    }

    [Fact]
    public async Task Imports_vouchers_from_sheet_with_dry_run()
    {
        var c = await app.LoginAsync();
        (await c.PostAsJsonAsync("/api/partners", new { code = "KHS1", name = "Khách S1", kinds = "Customer", isOrganization = true })).EnsureSuccessStatusCode();
        app.Sheets.Grid =
        [
            ["Ngày", "Loại", "Số CT gốc", "Diễn giải", "TK Nợ", "TK Có", "Số tiền", "Mã đối tượng Nợ", "Mã đối tượng Có", "Mã dự án"],
            ["05/12/2026", "PC", "PC-1", "Mua văn phòng phẩm", "6423", "1111", "350.000", "", "", ""],
            ["05/12/2026", "PC", "PC-1", "Thuế GTGT", "1331", "1111", "35.000", "", "", ""],
            ["06/12/2026", "BC", "", "Khách trả tiền", "1121", "131", "15.000.000", "", "khs1", ""],
        ];
        var dry = await (await c.PostAsJsonAsync("/api/vouchers/import-sheet", new { spreadsheet = Url })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(dry.GetProperty("errors").EnumerateArray());
        Assert.Equal(2, dry.GetProperty("vouchers").GetInt32());
        Assert.Equal(3, dry.GetProperty("lines").GetInt32());
        Assert.False(dry.GetProperty("committed").GetBoolean());
        var before = (await c.GetFromJsonAsync<JsonElement>("/api/vouchers?from=2026-12-01&to=2026-12-31")).GetProperty("total").GetInt32();
        Assert.Equal(0, before);

        var done = await (await c.PostAsJsonAsync("/api/vouchers/import-sheet?commit=true", new { spreadsheet = Url })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(done.GetProperty("committed").GetBoolean());
        Assert.Equal(2, (await c.GetFromJsonAsync<JsonElement>("/api/vouchers?from=2026-12-01&to=2026-12-31")).GetProperty("total").GetInt32());

        // TK cha / thiếu đối tượng / mã sai: không lưu gì.
        app.Sheets.Grid =
        [
            ["Ngày", "Diễn giải", "TK Nợ", "TK Có", "Số tiền", "Mã đối tượng Có"],
            ["07/12/2026", "Sai TK cha", "642", "1111", "100", ""],
            ["07/12/2026", "Thiếu đối tượng", "1121", "131", "100", ""],
            ["32/12/2026", "Sai ngày", "1121", "131", "100", "XXX"],
        ];
        var bad = await (await c.PostAsJsonAsync("/api/vouchers/import-sheet?commit=true", new { spreadsheet = Url })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, bad.GetProperty("errors").GetArrayLength());
        Assert.False(bad.GetProperty("committed").GetBoolean());
        Assert.Equal(2, (await c.GetFromJsonAsync<JsonElement>("/api/vouchers?from=2026-12-01&to=2026-12-31")).GetProperty("total").GetInt32());
    }
}
