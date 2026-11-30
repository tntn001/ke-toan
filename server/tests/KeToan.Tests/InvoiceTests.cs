using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;

namespace KeToan.Tests;

public class InvoiceTests(TestApp app) : IClassFixture<TestApp>
{
    private static MultipartFormDataContent Files(params (string name, string xml)[] files)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, xml) in files)
        {
            var c = new ByteArrayContent(Encoding.UTF8.GetBytes(xml));
            c.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
            form.Add(c, "files", name);
        }
        return form;
    }

    [Fact]
    public async Task Import_book_and_unbook_purchase_invoice()
    {
        var c = await app.LoginAsync();
        var s = await c.GetFromJsonAsync<JsonElement>("/api/settings/company");
        var settings = JsonSerializer.Deserialize<Dictionary<string, object?>>(s.GetRawText())!;
        settings["taxCode"] = "0109999999";
        (await c.PutAsJsonAsync("/api/settings/company", settings)).EnsureSuccessStatusCode();

        var r = await c.PostAsync("/api/invoices/import", Files(("hd1.xml", EInvoiceXmlTests.Sample()), ("hd1-copy.xml", EInvoiceXmlTests.Sample()),
            ("other.xml", EInvoiceXmlTests.Sample(buyer: "0101111111", number: "99")), ("bad.txt", "x")));
        var res = await r.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.True(res![0].GetProperty("ok").GetBoolean());
        Assert.False(res[1].GetProperty("ok").GetBoolean());                       // trùng
        Assert.Contains("đã có", res[1].GetProperty("message").GetString());
        Assert.Contains("khác MST công ty", res[2].GetProperty("warnings")[0].GetString()); // MST người mua không khớp
        Assert.False(res[3].GetProperty("ok").GetBoolean());
        var id = res[0].GetProperty("invoiceId").GetGuid();

        r = await c.PostAsJsonAsync($"/api/invoices/{id}/book", new { mainAccount = "6427", post = true });
        var vBody = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.IsSuccessStatusCode, vBody.ToString());
        var vid = vBody.GetProperty("id").GetGuid();
        var v = await c.GetFromJsonAsync<JsonElement>($"/api/vouchers/{vid}");
        Assert.Equal("Purchase", v.GetProperty("type").GetString());
        var lines = v.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(4, lines.Count); // 2 thuế suất × (tiền hàng + thuế)
        Assert.Equal(6030000m, lines.Sum(l => l.GetProperty("amount").GetDecimal()));
        Assert.Equal(530000m, lines.Where(l => l.GetProperty("debitAccount").GetString() == "1331").Sum(l => l.GetProperty("amount").GetDecimal()));

        // Nhà cung cấp được tạo từ MST; công nợ 331 theo đối tượng.
        var partners = await c.GetFromJsonAsync<JsonElement[]>("/api/partners?q=0312345678");
        Assert.Equal("NCC-0312345678", partners!.Single().GetProperty("code").GetString());
        var ap = await c.GetFromJsonAsync<JsonElement[]>("/api/reports/partner-summary?account=331&from=2026-11-01&to=2026-11-30");
        Assert.Equal(6030000m, ap!.Single().GetProperty("closingCredit").GetDecimal());

        // Không hạch toán hai lần; bỏ ghi sổ + xóa chứng từ thì hóa đơn trở về "New".
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync($"/api/invoices/{id}/book", new { mainAccount = "6427" })).StatusCode);
        (await c.PostAsync($"/api/vouchers/{vid}/unpost", null)).EnsureSuccessStatusCode();
        (await c.DeleteAsync($"/api/vouchers/{vid}")).EnsureSuccessStatusCode();
        var inv = await c.GetFromJsonAsync<JsonElement>($"/api/invoices/{id}");
        Assert.Equal("New", inv.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, inv.GetProperty("voucherId").ValueKind);
    }

    [Fact]
    public async Task Opening_balances_parse_from_excel()
    {
        var c = await app.LoginAsync();
        (await c.PostAsJsonAsync("/api/partners", new { code = "KHX", name = "Khách X", kinds = "Customer", isOrganization = true })).EnsureSuccessStatusCode();
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("S");
        ws.Cell(1, 1).Value = "Bảng số dư";
        string[] h = ["Số hiệu TK", "Mã đối tượng", "Mã dự án", "Dư Nợ", "Dư Có"];
        for (var i = 0; i < h.Length; i++) ws.Cell(3, i + 1).Value = h[i];
        ws.Cell(4, 1).Value = "1121"; ws.Cell(4, 4).Value = 100000000;
        ws.Cell(5, 1).Value = "131"; ws.Cell(5, 2).Value = "khx"; ws.Cell(5, 4).Value = "20.000.000";
        ws.Cell(6, 1).Value = "4111"; ws.Cell(6, 5).Value = 120000000;
        ws.Cell(7, 1).Value = "131"; ws.Cell(7, 4).Value = 5;          // thiếu đối tượng
        ws.Cell(8, 1).Value = "111"; ws.Cell(8, 4).Value = 5;          // TK có TK con
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        var form = new MultipartFormDataContent { { new ByteArrayContent(ms.ToArray()), "file", "sodu.xlsx" } };
        var r = await c.PostAsync("/api/opening-balances/parse-excel", form);
        var body = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.IsSuccessStatusCode, body.ToString());
        Assert.Equal(3, body.GetProperty("rows").GetArrayLength());
        var errors = body.GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Equal(2, errors.Count);
        Assert.Contains("Dòng 7", errors[0]);
        Assert.Contains("Dòng 8", errors[1]);
        Assert.Equal(20000000m, body.GetProperty("rows")[1].GetProperty("debit").GetDecimal());

        var tpl = await c.GetAsync("/api/opening-balances/template");
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", tpl.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Import_and_book_sale_invoice()
    {
        var c = await app.LoginAsync();
        var s = await c.GetFromJsonAsync<JsonElement>("/api/settings/company");
        var settings = JsonSerializer.Deserialize<Dictionary<string, object?>>(s.GetRawText())!;
        settings["taxCode"] = "0109999999";
        (await c.PutAsJsonAsync("/api/settings/company", settings)).EnsureSuccessStatusCode();

        // Công ty là người bán, khách hàng là người mua.
        var r = await c.PostAsync("/api/invoices/import?direction=Sale", Files(("ban1.xml", EInvoiceXmlTests.Sample(seller: "0109999999", buyer: "0312345678", number: "88"))));
        var res = await r.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.True(res![0].GetProperty("ok").GetBoolean(), res[0].ToString());
        Assert.Equal(0, res[0].GetProperty("warnings").EnumerateArray().Count(w => w.GetString()!.Contains("khác MST công ty")));
        var id = res[0].GetProperty("invoiceId").GetGuid();
        var list = await c.GetFromJsonAsync<JsonElement[]>("/api/invoices?direction=Sale&q=0312345678");
        Assert.Single(list!);

        r = await c.PostAsJsonAsync($"/api/invoices/{id}/book", new { mainAccount = "5111", post = true });
        var vBody = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.IsSuccessStatusCode, vBody.ToString());
        var v = await c.GetFromJsonAsync<JsonElement>($"/api/vouchers/{vBody.GetProperty("id").GetGuid()}");
        Assert.Equal("Sale", v.GetProperty("type").GetString());
        var lines = v.GetProperty("lines").EnumerateArray().ToList();
        Assert.All(lines, l => Assert.Equal("131", l.GetProperty("debitAccount").GetString()));
        Assert.Equal(530000m, lines.Where(l => l.GetProperty("creditAccount").GetString() == "33311").Sum(l => l.GetProperty("amount").GetDecimal()));
        var partner = (await c.GetFromJsonAsync<JsonElement[]>("/api/partners?q=0312345678"))!.Single();
        Assert.Contains("Customer", partner.GetProperty("kinds").GetString());

        var vat = await c.GetFromJsonAsync<JsonElement>("/api/vat/2026/4");
        Assert.Equal(530000m, vat.GetProperty("outputTax").GetDecimal());
        Assert.Single(vat.GetProperty("saleInvoices").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Distinct());
    }
}
