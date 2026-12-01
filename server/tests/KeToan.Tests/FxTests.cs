using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace KeToan.Tests;

public class FxTests(TestApp app) : IClassFixture<TestApp>
{
    private static async Task<JsonElement> Ok(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, body);
        return JsonDocument.Parse(body).RootElement;
    }

    [Fact]
    public async Task Store_revenue_collection_expense_and_revaluation()
    {
        var c = await app.LoginAsync();
        var g = (await Ok(await c.PostAsJsonAsync("/api/partners", new { code = "GOOGLE", name = "Google Asia Pacific", kinds = "Customer", isOrganization = true, country = "SG" })))
            .GetProperty("id").GetGuid();
        await Ok(await c.PutAsJsonAsync("/api/fx/rates", new { date = "2026-10-31", currency = "usd", buyRate = 25_000m, sellRate = 25_300m, source = "MBBank" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/fx/rates", new { date = "2026-10-31", currency = "USD", buyRate = 25_300m, sellRate = 25_000m })).StatusCode);

        object Settle(string type, string date, string desc, decimal fc, decimal rate, string dr, Guid? drP, string cr, Guid? crP) =>
            new { type, date, description = desc, currency = "USD", amountFc = fc, rate, debitAccount = dr, debitPartnerId = drP, creditAccount = cr, creditPartnerId = crP, post = true };

        await Ok(await c.PostAsJsonAsync("/api/fx/settle", Settle("Sale", "2026-10-31", "Doanh thu Google Play tháng 10", 1000m, 25_000m, "131", g, "5112", null)));
        // Thu tiền: tỷ giá 25.300, ghi sổ 25.000 → lãi 300.000.
        var preview = await Ok(await c.PostAsJsonAsync("/api/fx/settle/preview", Settle("BankReceipt", "2026-11-25", "Google thanh toán", 1000m, 25_300m, "1122", null, "131", g)));
        Assert.Equal(25_000m, preview.GetProperty("creditBookRate").GetDecimal());
        Assert.Equal(2, preview.GetProperty("lines").GetArrayLength());
        await Ok(await c.PostAsJsonAsync("/api/fx/settle", Settle("BankReceipt", "2026-11-25", "Google thanh toán", 1000m, 25_300m, "1122", null, "131", g)));
        await Ok(await c.PostAsJsonAsync("/api/fx/settle", Settle("Sale", "2026-11-30", "Doanh thu Google Play tháng 11", 500m, 25_100m, "131", g, "5112", null)));
        // Chi phí bằng USD: theo tỷ giá ghi sổ của 1122 (25.300), không chênh lệch.
        await Ok(await c.PostAsJsonAsync("/api/fx/settle", Settle("BankPayment", "2026-12-05", "Phí Google Workspace", 100m, 25_600m, "6427", null, "1122", null)));
        // Không thu quá số dư nguyên tệ: hết số dư → báo lỗi.
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/fx/settle", Settle("BankPayment", "2026-12-05", "x", 10m, 25_600m, "331", g, "1121", null))).StatusCode);

        var pos = await c.GetFromJsonAsync<JsonElement[]>("/api/fx/positions?at=2026-12-31");
        var bank = pos!.Single(p => p.GetProperty("account").GetString() == "1122");
        Assert.Equal(900m, bank.GetProperty("fc").GetDecimal());
        Assert.Equal(22_770_000m, bank.GetProperty("vnd").GetDecimal());
        var recv = pos!.Single(p => p.GetProperty("account").GetString() == "131");
        Assert.Equal(500m, recv.GetProperty("fc").GetDecimal());
        Assert.Equal(12_550_000m, recv.GetProperty("vnd").GetDecimal());

        // Đánh giá lại 31/12: mua 25.500, bán 25.800.
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/fx/revaluation?date=2026-12-31&currency=USD")).StatusCode); // chưa có tỷ giá
        await Ok(await c.PutAsJsonAsync("/api/fx/rates", new { date = "2026-12-31", currency = "USD", buyRate = 25_500m, sellRate = 25_800m }));
        var rv = await c.GetFromJsonAsync<JsonElement>("/api/fx/revaluation?date=2026-12-31&currency=USD");
        Assert.Equal(380_000m, rv.GetProperty("gain").GetDecimal());
        Assert.Equal(0m, rv.GetProperty("loss").GetDecimal());
        await Ok(await c.PostAsJsonAsync("/api/fx/revaluation", new { date = "2026-12-31", currency = "USD", post = true }));
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/fx/revaluation", new { date = "2026-12-31", currency = "USD", post = true })).StatusCode);

        var tb = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/trial-balance?from=2026-10-01&to=2026-12-31");
        decimal Cl(string code, string side) => tb!.Where(x => x.GetProperty("code").GetString() == code).Select(x => x.GetProperty(side).GetDecimal()).SingleOrDefault();
        Assert.Equal(22_950_000m, Cl("1122", "closingDebit"));
        Assert.Equal(12_750_000m, Cl("131", "closingDebit"));
        Assert.Equal(0m, Cl("413", "closingDebit") + Cl("413", "closingCredit"));
        Assert.Equal(680_000m, Cl("515", "periodCredit"));       // 300.000 thu tiền + 380.000 đánh giá lại
        Assert.Equal(2_530_000m, Cl("6427", "periodDebit"));
    }
}
