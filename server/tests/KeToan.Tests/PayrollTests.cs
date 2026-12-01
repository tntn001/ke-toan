using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace KeToan.Tests;

public class PayrollTests(TestApp app) : IClassFixture<TestApp>
{
    private static object Emp(string code, string name, string type, decimal salary, string pit, bool ins = true, string? end = null, string payable = "334") => new
    {
        code, fullName = name, contractType = type, startDate = "2026-01-01", endDate = end, baseSalary = salary, taxableAllowance = 0, nonTaxableAllowance = 0,
        dependents = 0, socialInsurance = ins, pitMethod = pit, expenseAccount = "6421", payableAccount = payable, isActive = true,
    };

    [Fact]
    public async Task Payroll_run_calculates_books_and_unbooks()
    {
        var c = await app.LoginAsync();
        var p = await c.GetFromJsonAsync<JsonElement>("/api/legal-params");
        Assert.Contains(p.GetProperty("parameters").EnumerateArray(), x => x.GetProperty("key").GetString() == "MIN_WAGE_R1" && x.GetProperty("value").GetDecimal() == 5310000);

        (await c.PostAsJsonAsync("/api/employees", Emp("NV01", "Nguyễn Văn A", "Indefinite", 20_000_000, "Progressive"))).EnsureSuccessStatusCode();
        var r = await c.PostAsJsonAsync("/api/employees", Emp("CTV01", "Trần Thị B", "Service", 5_000_000, "Flat", ins: true, end: "2026-12-31", payable: "3388"));
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var partners = await c.GetFromJsonAsync<JsonElement[]>("/api/partners?q=CTV01");
        Assert.Contains("Contractor", partners!.Single().GetProperty("kinds").GetString());

        r = await c.PostAsJsonAsync("/api/payroll", new { year = 2026, month = 11, standardDays = 22 });
        var run = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.IsSuccessStatusCode, run.ToString());
        var lines = run.GetProperty("lines").EnumerateArray().ToList();
        var nv = lines.Single(l => l.GetProperty("employeeCode").GetString() == "NV01");
        Assert.Equal(17_780_000m, nv.GetProperty("netPay").GetDecimal());
        var ctv = lines.Single(l => l.GetProperty("employeeCode").GetString() == "CTV01");
        Assert.Equal(400_000m, ctv.GetProperty("eeSocial").GetDecimal());   // CTV có BHXH theo lựa chọn
        Assert.Equal(500_000m, ctv.GetProperty("pit").GetDecimal());
        Assert.True(ctv.GetProperty("unemployment").GetBoolean());          // HĐ 12 tháng

        // Sửa ngày công → tính lại.
        var runId = run.GetProperty("id").GetGuid();
        r = await c.PutAsJsonAsync($"/api/payroll/{runId}/lines", new[] { new { id = nv.GetProperty("id").GetGuid(), workDays = 11m, bonus = 1_000_000m, taxableAllowance = 0m, nonTaxableAllowance = 0m, otherDeduction = 0m } });
        run = await r.Content.ReadFromJsonAsync<JsonElement>();
        nv = run.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("employeeCode").GetString() == "NV01");
        Assert.Equal(11_000_000m, nv.GetProperty("gross").GetDecimal());

        r = await c.PostAsJsonAsync($"/api/payroll/{runId}/book", new { post = true });
        var v = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.IsSuccessStatusCode, v.ToString());
        var tb = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/trial-balance?from=2026-11-01&to=2026-11-30");
        decimal Cr(string code) => tb!.Single(x => x.GetProperty("code").GetString() == code).GetProperty("closingCredit").GetDecimal();
        Assert.Equal(nv.GetProperty("netPay").GetDecimal(), (await c.GetFromJsonAsync<JsonElement[]>("/api/reports/partner-summary?account=334&from=2026-11-01&to=2026-11-30"))!.Single().GetProperty("closingCredit").GetDecimal());
        Assert.Equal(500_000m, Cr("3335"));
        Assert.True(Cr("3383") > 0);

        Assert.Equal(HttpStatusCode.Conflict, (await c.PutAsJsonAsync($"/api/payroll/{runId}/lines", Array.Empty<object>())).StatusCode);
        var vid = v.GetProperty("id").GetGuid();
        (await c.PostAsync($"/api/vouchers/{vid}/unpost", null)).EnsureSuccessStatusCode();
        (await c.DeleteAsync($"/api/vouchers/{vid}")).EnsureSuccessStatusCode();
        run = await c.GetFromJsonAsync<JsonElement>($"/api/payroll/{runId}");
        Assert.Equal("Draft", run.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/payroll", new { year = 2026, month = 11, standardDays = 22 })).StatusCode);
    }
}
