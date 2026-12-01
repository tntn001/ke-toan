using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace KeToan.Tests;

public class ReportingTests(TestApp app) : IClassFixture<TestApp>
{
    private static object L(string dr, string cr, decimal amount, Guid? drP = null, Guid? crP = null) =>
        new { description = "x", debitAccount = dr, creditAccount = cr, amount, debitPartnerId = drP, creditPartnerId = crP };

    private static async Task Post(HttpClient c, string date, params object[] lines)
    {
        var r = await c.PostAsJsonAsync("/api/vouchers", new { type = "General", postingDate = date, description = "x", lines, post = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Depreciation_vat_and_financial_statements()
    {
        var c = await app.LoginAsync();
        var r = await c.PostAsJsonAsync("/api/partners", new { code = "KH1", name = "Khách 1", kinds = "Customer", isOrganization = true });
        var kh = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Góp vốn, mua TSCĐ 36 triệu (3 năm), bán dịch vụ có thuế 10%.
        await Post(c, "2026-07-01", L("1121", "4111", 500_000_000));
        await Post(c, "2026-07-02", L("211", "1121", 36_000_000));
        await Post(c, "2026-07-10", L("131", "5111", 100_000_000, drP: kh), L("131", "33311", 10_000_000, drP: kh));

        // Hóa đơn đầu vào (mẫu tự tạo) hạch toán trong quý 4.
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(EInvoiceXmlTests.Sample().Replace("2026-11-15", "2026-07-15")));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        form.Add(file, "files", "hd.xml");
        var imp = await (await c.PostAsync("/api/invoices/import", form)).Content.ReadFromJsonAsync<JsonElement[]>();
        var invId = imp![0].GetProperty("invoiceId").GetGuid();
        (await c.PostAsJsonAsync($"/api/invoices/{invId}/book", new { mainAccount = "6427", post = true })).EnsureSuccessStatusCode();

        r = await c.PostAsJsonAsync("/api/assets", new
        {
            code = "TS01", name = "Máy trạm dựng phim", kind = "FixedAsset", cost = 36_000_000, startDate = "2026-07-01", months = 36,
            openingAccumulated = 0, openingMonthsUsed = 0, assetAccount = "211", accumulatedAccount = "2141", expenseAccount = "6424", status = "Active",
        });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        r = await c.PostAsJsonAsync("/api/assets/depreciation", new { year = 2026, month = 7, post = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/assets/depreciation", new { year = 2026, month = 7, post = true })).StatusCode);

        // Thuế GTGT quý 3.
        var vat = await c.GetFromJsonAsync<JsonElement>("/api/vat/2026/3");
        Assert.Equal(530_000m, vat.GetProperty("inputTax").GetDecimal());
        Assert.Equal(10_000_000m, vat.GetProperty("outputTax").GetDecimal());        // từ chứng từ tay → "khác"
        Assert.Equal(10_000_000m, vat.GetProperty("otherOutputTax").GetDecimal());
        Assert.Equal(9_470_000m, vat.GetProperty("payable").GetDecimal());
        Assert.Equal(100_000_000m, vat.GetProperty("revenue").GetDecimal());
        (await c.PostAsync("/api/vat/2026/3/offset", null)).EnsureSuccessStatusCode();
        var tb = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/trial-balance?from=2026-07-01&to=2026-09-30");
        Assert.DoesNotContain(tb!, x => x.GetProperty("code").GetString() == "1331" && x.GetProperty("closingDebit").GetDecimal() != 0);
        Assert.True((await c.GetFromJsonAsync<JsonElement>("/api/vat/2026/3")).GetProperty("offsetDone").GetBoolean());

        // Kết quả kinh doanh: DT 100tr; CP QLDN = 5,5tr dịch vụ + 1tr khấu hao.
        var pl = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/income-statement?from=2026-07-01&to=2026-09-30");
        decimal V(JsonElement[] rows, string code) => rows.Single(x => x.GetProperty("code").GetString() == code).GetProperty("current").GetDecimal();
        Assert.Equal(100_000_000m, V(pl!, "01"));
        Assert.Equal(6_500_000m, V(pl!, "26"));
        Assert.Equal(93_500_000m, V(pl!, "60"));

        // Tình hình tài chính cân (chưa kết chuyển cũng cân).
        var bs = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/balance-sheet?at=2026-09-30");
        Assert.Equal(V(bs!, "270"), V(bs!, "440"));
        Assert.Equal(35_000_000m, V(bs!, "221"));
        Assert.Equal(110_000_000m, V(bs!, "131"));
        var dash = await c.GetFromJsonAsync<JsonElement>("/api/reports/dashboard?at=2026-09-30");
        Assert.Equal(110_000_000m, dash.GetProperty("receivable").GetDecimal());
    }
}
