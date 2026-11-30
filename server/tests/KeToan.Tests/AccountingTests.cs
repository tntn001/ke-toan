using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace KeToan.Tests;

public class AccountingTests(TestApp app) : IClassFixture<TestApp>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    private async Task<Guid> PartnerAsync(HttpClient c, string code, string kinds = "Customer")
    {
        var r = await c.PostAsJsonAsync("/api/partners", new { code, name = "Đối tượng " + code, kinds, isOrganization = true });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static object Line(string dr, string cr, decimal amount, Guid? drP = null, Guid? crP = null, string desc = "") =>
        new { description = desc, debitAccount = dr, creditAccount = cr, amount, debitPartnerId = drP, creditPartnerId = crP };

    private static async Task<JsonElement> Voucher(HttpClient c, string type, string date, string desc, bool post, params object[] lines)
    {
        var r = await c.PostAsJsonAsync("/api/vouchers", new { type, postingDate = date, description = desc, lines, post });
        var body = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.IsSuccessStatusCode, body.ToString());
        return body;
    }

    [Fact]
    public async Task Chart_of_accounts_is_seeded_from_tt99()
    {
        var c = await app.LoginAsync();
        var accounts = await c.GetFromJsonAsync<JsonElement[]>("/api/accounts");
        var codes = accounts!.Select(a => a.GetProperty("code").GetString()).ToHashSet();
        Assert.Contains("215", codes);     // mới trong TT99
        Assert.Contains("4212", codes);
        Assert.DoesNotContain("461", codes); // bỏ trong TT99
        Assert.Contains("5112", codes);    // chi tiết doanh nghiệp mở: doanh thu IAP
        Assert.True(accounts!.First(a => a.GetProperty("code").GetString() == "111").GetProperty("hasChildren").GetBoolean());
    }

    [Fact]
    public async Task Posting_to_parent_or_without_partner_is_rejected()
    {
        var c = await app.LoginAsync();
        var r = await c.PostAsJsonAsync("/api/vouchers", new { type = "General", postingDate = "2026-01-05", description = "x", lines = new[] { Line("111", "4111", 1000) } });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("tài khoản chi tiết", await r.Content.ReadAsStringAsync());
        r = await c.PostAsJsonAsync("/api/vouchers", new { type = "General", postingDate = "2026-01-05", description = "x", lines = new[] { Line("131", "5111", 1000) } });
        Assert.Contains("đối tượng", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Full_cycle_trial_balance_closing_and_lock()
    {
        var c = await app.LoginAsync();
        var cust = await PartnerAsync(c, "KH01");
        var sup = await PartnerAsync(c, "NCC01", "Supplier");
        var cust2 = await PartnerAsync(c, "KH02");

        // Opening: capital 500m in bank; customer KH02 owes 20m (debit) — 520m vs 500m + 20m retained
        (await c.PutAsJsonAsync("/api/opening-balances", new object[]
        {
            new { accountCode = "1121", debit = 500_000_000m, credit = 0m },
            new { accountCode = "131", partnerId = cust2, debit = 20_000_000m, credit = 0m },
            new { accountCode = "4111", credit = 500_000_000m, debit = 0m },
            new { accountCode = "4211", credit = 20_000_000m, debit = 0m },
        })).EnsureSuccessStatusCode();

        // Sale 100m + VAT 10m to KH01; customer prepays 5m more than owed on KH02 later
        await Voucher(c, "Sale", "2026-02-10", "Bán dịch vụ thiết kế", true,
            Line("131", "5111", 100_000_000m, drP: cust), Line("131", "33311", 10_000_000m, drP: cust));
        await Voucher(c, "BankReceipt", "2026-02-20", "KH02 trả tiền và ứng trước", true,
            Line("1121", "131", 25_000_000m, crP: cust2));
        // Purchase service 30m + VAT 3m on credit, salary expense 40m
        await Voucher(c, "Purchase", "2026-02-15", "Thuê render", true,
            Line("6427", "331", 30_000_000m, crP: sup), Line("1331", "331", 3_000_000m, crP: sup));
        await Voucher(c, "General", "2026-02-28", "Lương tháng 2", true, Line("6421", "1121", 40_000_000m));
        // A draft must not affect reports
        await Voucher(c, "General", "2026-02-28", "Nháp", false, Line("6428", "1111", 1_000_000m));

        var tb = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/trial-balance?from=2026-02-01&to=2026-02-28", J);
        JsonElement Row(string code) => tb!.Single(r => r.GetProperty("code").GetString() == code);
        decimal D(JsonElement r, string p) => r.GetProperty(p).GetDecimal();

        // 131 is two-sided: KH01 owes 110m (debit), KH02 prepaid 5m (credit) — not netted.
        Assert.Equal(110_000_000m, D(Row("131"), "closingDebit"));
        Assert.Equal(5_000_000m, D(Row("131"), "closingCredit"));
        Assert.Equal(20_000_000m, D(Row("131"), "openingDebit"));
        // Bank: 500 + 25 − 40 = 485m, rolled up to 112
        Assert.Equal(485_000_000m, D(Row("112"), "closingDebit"));
        // Totals balance
        var leaves = tb!.Where(r => r.GetProperty("isLeaf").GetBoolean()).ToList();
        Assert.Equal(leaves.Sum(r => D(r, "periodDebit")), leaves.Sum(r => D(r, "periodCredit")));
        Assert.Equal(leaves.Sum(r => D(r, "closingDebit")), leaves.Sum(r => D(r, "closingCredit")));

        // Closing: revenue 100m − expenses 70m = profit 30m to 4212
        var preview = await c.GetFromJsonAsync<JsonElement[]>("/api/closing/2026/2", J);
        Assert.Contains(preview!, l => l.GetProperty("debitAccount").GetString() == "911" && l.GetProperty("creditAccount").GetString() == "4212" && l.GetProperty("amount").GetDecimal() == 30_000_000m);
        (await c.PostAsync("/api/closing/2026/2", null)).EnsureSuccessStatusCode();
        tb = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/trial-balance?from=2026-02-01&to=2026-02-28", J);
        Assert.Equal(30_000_000m, D(Row("4212"), "closingCredit"));
        Assert.Equal(0m, D(Row("911"), "closingDebit") + D(Row("911"), "closingCredit"));
        // Closing again is refused; nothing left in result accounts for March
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync("/api/closing/2026/2", null)).StatusCode);

        // Lock fails while a draft exists, succeeds after deleting it; then posting into Feb is refused
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync("/api/periods/2026/2/lock", null)).StatusCode);
        var drafts = await c.GetFromJsonAsync<JsonElement>("/api/vouchers?status=Draft", J);
        foreach (var d in drafts.GetProperty("items").EnumerateArray())
            (await c.DeleteAsync($"/api/vouchers/{d.GetProperty("id").GetGuid()}")).EnsureSuccessStatusCode();
        (await c.PostAsync("/api/periods/2026/2/lock", null)).EnsureSuccessStatusCode();
        var late = await c.PostAsJsonAsync("/api/vouchers", new { type = "General", postingDate = "2026-02-27", description = "trễ", lines = new[] { Line("6428", "1111", 1000) } });
        Assert.Equal(HttpStatusCode.BadRequest, late.StatusCode);
        Assert.Contains("khóa sổ", await late.Content.ReadAsStringAsync());

        // Ledger of 131 for KH01: opening 0, closing 110m
        var led = await c.GetFromJsonAsync<JsonElement>($"/api/reports/ledger?account=131&from=2026-02-01&to=2026-02-28&partnerId={cust}", J);
        Assert.Equal(110_000_000m, led.GetProperty("closing").GetDecimal());
        Assert.Equal(2, led.GetProperty("rows").GetArrayLength());

        // Excel export works
        var x = await c.GetAsync("/api/reports/trial-balance?from=2026-02-01&to=2026-02-28&excel=true");
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", x.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Voucher_numbers_are_sequential_per_type_and_year()
    {
        var c = await app.LoginAsync();
        var a = await Voucher(c, "CashPayment", "2027-03-01", "Chi 1", false, Line("6428", "1111", 1000));
        var b = await Voucher(c, "CashPayment", "2027-03-02", "Chi 2", false, Line("6428", "1111", 1000));
        Assert.Equal("PC2027-00001", a.GetProperty("number").GetString());
        Assert.Equal("PC2027-00002", b.GetProperty("number").GetString());
    }
}
