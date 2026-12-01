using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KeToan.Domain.Legal;

namespace KeToan.Tests;

public class LegalDocumentsTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact]
    public void Status_by_effective_dates()
    {
        var d = new LegalDocument { Number = "x", Title = "x", Field = "x", EffectiveFrom = new(2020, 7, 1), EffectiveTo = new(2026, 7, 1) };
        Assert.Equal("Upcoming", d.StatusAt(new(2020, 6, 30)));
        Assert.Equal("InForce", d.StatusAt(new(2026, 6, 30)));
        Assert.Equal("Expired", d.StatusAt(new(2026, 7, 1)));
        Assert.Equal("InForce", new LegalDocument { Number = "y", Title = "y", Field = "y" }.StatusAt(new(2026, 1, 1)));
    }

    [Fact]
    public async Task Seeded_list_and_crud()
    {
        var c = await app.LoginAsync();
        var list = await c.GetFromJsonAsync<JsonElement[]>("/api/legal-documents");
        Assert.Contains(list!, x => x.GetProperty("number").GetString() == "48/2024/QH15");
        Assert.All(list!, x => Assert.False(string.IsNullOrEmpty(x.GetProperty("status").GetString())));

        var dup = await c.PostAsJsonAsync("/api/legal-documents", new { number = "48/2024/QH15", title = "x", field = "Thuế GTGT", verified = false });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);
        var bad = await c.PostAsJsonAsync("/api/legal-documents", new { number = "1/2026/TT-BTC", title = "x", field = "Khác", url = "javascript:alert(1)", verified = false });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var r = await c.PostAsJsonAsync("/api/legal-documents", new { number = "1/2026/TT-BTC", title = "Thông tư thử", field = "Khác", url = "https://example.com/a", verified = false });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/legal-documents/{id}")).StatusCode);
    }
}
