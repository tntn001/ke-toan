using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace KeToan.Tests;

/// <summary>
/// OCR chạy Tesseract thật (cần tesseract-ocr, tesseract-ocr-vie, poppler-utils; CI có cài).
/// Đặt KETOAN_SKIP_OCR=1 để bỏ qua trên máy chưa cài.
/// </summary>
public class OcrTests(TestApp app) : IClassFixture<TestApp>
{
    private static bool Skip => Environment.GetEnvironmentVariable("KETOAN_SKIP_OCR") == "1";

    private static MultipartFormDataContent File(string name, string mime)
    {
        var bytes = System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(mime);
        return new MultipartFormDataContent { { content, "file", name } };
    }

    private async Task<HttpClient> ClientAsync()
    {
        var c = await app.LoginAsync();
        var s = await c.GetFromJsonAsync<JsonElement>("/api/settings/company");
        var settings = JsonSerializer.Deserialize<Dictionary<string, object?>>(s.GetRawText())!;
        settings["taxCode"] = "0399999999";
        (await c.PutAsJsonAsync("/api/settings/company", settings)).EnsureSuccessStatusCode();
        return c;
    }

    [Theory]
    [InlineData("hoa-don-mau.png", "image/png")]
    [InlineData("hoa-don-mau.pdf", "application/pdf")]
    public async Task Recognizes_invoice_image_and_pdf(string file, string mime)
    {
        if (Skip) return;
        var c = await ClientAsync();
        Assert.True((await c.GetFromJsonAsync<JsonElement>("/api/ocr/status")).GetProperty("available").GetBoolean());
        var r = await c.PostAsync("/api/ocr", File(file, mime));
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var f = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fields");
        Assert.Equal("C26TMA", f.GetProperty("series").GetString());
        Assert.Equal("456", f.GetProperty("number").GetString());
        Assert.Equal("2026-10-20", f.GetProperty("issueDate").GetString());
        Assert.Equal("0301234567", f.GetProperty("sellerTaxCode").GetString());
        Assert.Equal("0399999999", f.GetProperty("buyerTaxCode").GetString());
        Assert.Equal(12_000_000m, f.GetProperty("totalBeforeTax").GetDecimal());
        Assert.Equal(1_200_000m, f.GetProperty("vatAmount").GetDecimal());
        Assert.Equal(13_200_000m, f.GetProperty("totalAmount").GetDecimal());
    }

    [Fact]
    public async Task Rejects_unsupported_file_and_saves_manual_invoice()
    {
        var c = await ClientAsync();
        var bad = new MultipartFormDataContent { { new StringContent("x"), "file", "a.docx" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/api/ocr", bad)).StatusCode);

        var input = new
        {
            templateCode = "1", series = "C26TMA", number = "00000456", issueDate = "2026-10-20", sellerTaxCode = "0301234567", sellerName = "CÔNG TY TNHH PHẦN MỀM MẪU",
            buyerTaxCode = "0399999999", fileName = "hoa-don-mau.png",
            lines = new[] { new { name = "Bản quyền phần mềm", amount = 12_000_000m, vatRate = "10%", vatAmount = 1_200_000m } },
        };
        var r = await c.PostAsJsonAsync("/api/invoices/manual", input);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invoiceId").GetGuid();
        var inv = await c.GetFromJsonAsync<JsonElement>($"/api/invoices/{id}");
        Assert.Equal(13_200_000m, inv.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/invoices/manual", input)).StatusCode);   // trùng
    }
}
