using System.Text.Json;
using System.Text.RegularExpressions;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using KeToan.Domain.Common;

namespace KeToan.Api.Infrastructure;

public class GoogleOptions
{
    /// <summary>Đường dẫn file JSON khóa service account (Google__ServiceAccountKeyFile).</summary>
    public string? ServiceAccountKeyFile { get; set; }
}

public record SheetsStatus(bool Configured, string? ServiceAccountEmail, string? Error);

/// <summary>Đọc/ghi Google Sheets bằng service account. Người dùng chia sẻ sheet cho email của service account.</summary>
public interface IGoogleSheets
{
    SheetsStatus Status();
    Task<List<List<string>>> ReadAsync(string spreadsheet, string range, CancellationToken ct);
    /// <summary>Ghi đè toàn bộ một tab (tạo tab nếu chưa có). Trả về đường dẫn mở tab.</summary>
    Task<string> WriteTabAsync(string spreadsheet, string tab, IList<IList<object?>> values, CancellationToken ct);
}

public static partial class SheetIds
{
    /// <summary>Nhận đường dẫn https://docs.google.com/spreadsheets/d/{id}/... hoặc chính id.</summary>
    public static string Parse(string? input)
    {
        var s = input?.Trim() ?? "";
        var m = UrlRe().Match(s);
        if (m.Success) return m.Groups[1].Value;
        if (IdRe().IsMatch(s)) return s;
        throw new DomainException("Đường dẫn Google Sheets không hợp lệ. Dán đường dẫn dạng https://docs.google.com/spreadsheets/d/...");
    }

    public static string TabName(string? tab, string fallback)
    {
        var t = string.IsNullOrWhiteSpace(tab) ? fallback : tab.Trim();
        t = Regex.Replace(t, @"[\[\]\*\?/\\:]", "-");
        return t.Length > 90 ? t[..90] : t;
    }

    [GeneratedRegex(@"/spreadsheets/d/([A-Za-z0-9_-]{20,})")]
    private static partial Regex UrlRe();
    [GeneratedRegex(@"^[A-Za-z0-9_-]{20,}$")]
    private static partial Regex IdRe();
}

public class GoogleSheetsService(Microsoft.Extensions.Options.IOptions<GoogleOptions> options, ILogger<GoogleSheetsService> log) : IGoogleSheets
{
    private readonly Lazy<(SheetsService? Service, SheetsStatus Status)> client = new(() => Create(options.Value, log));

    private static (SheetsService?, SheetsStatus) Create(GoogleOptions o, ILogger log)
    {
        if (string.IsNullOrWhiteSpace(o.ServiceAccountKeyFile))
            return (null, new(false, null, "Chưa cấu hình service account (biến môi trường Google__ServiceAccountKeyFile)."));
        if (!File.Exists(o.ServiceAccountKeyFile))
            return (null, new(false, null, "Không tìm thấy file khóa service account trên máy chủ."));
        try
        {
            var json = File.ReadAllText(o.ServiceAccountKeyFile);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.GetProperty("type").GetString() != "service_account")
                return (null, new(false, null, "File khóa không phải loại service account."));
            var email = doc.RootElement.GetProperty("client_email").GetString();
            var credential = CredentialFactory.FromJson<ServiceAccountCredential>(json).ToGoogleCredential().CreateScoped(SheetsService.Scope.Spreadsheets);
            var service = new SheetsService(new BaseClientService.Initializer { HttpClientInitializer = credential, ApplicationName = "KeToan" });
            return (service, new(true, email, null));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            log.LogWarning(e, "Service account key invalid");
            return (null, new(false, null, "File khóa service account không hợp lệ."));
        }
    }

    public SheetsStatus Status() => client.Value.Status;

    private SheetsService Service => client.Value.Service ?? throw new DomainException(client.Value.Status.Error ?? "Chưa cấu hình Google Sheets.");

    public async Task<List<List<string>>> ReadAsync(string spreadsheet, string range, CancellationToken ct)
    {
        var req = Service.Spreadsheets.Values.Get(SheetIds.Parse(spreadsheet), string.IsNullOrWhiteSpace(range) ? "A1:Z5000" : range.Trim());
        req.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var res = await Call(() => req.ExecuteAsync(ct));
        return (res.Values ?? []).Select(r => r.Select(c => c?.ToString() ?? "").ToList()).ToList();
    }

    public async Task<string> WriteTabAsync(string spreadsheet, string tab, IList<IList<object?>> values, CancellationToken ct)
    {
        var id = SheetIds.Parse(spreadsheet);
        var getReq = Service.Spreadsheets.Get(id);
        getReq.Fields = "sheets.properties(sheetId,title)";
        var ss = await Call(() => getReq.ExecuteAsync(ct));
        var sheet = ss.Sheets?.FirstOrDefault(s => s.Properties.Title == tab);
        int? sheetId = sheet?.Properties.SheetId;
        if (sheet is null)
        {
            var add = new BatchUpdateSpreadsheetRequest { Requests = [new Request { AddSheet = new AddSheetRequest { Properties = new SheetProperties { Title = tab } } }] };
            var r = await Call(() => Service.Spreadsheets.BatchUpdate(add, id).ExecuteAsync(ct));
            sheetId = r.Replies[0].AddSheet.Properties.SheetId;
        }
        var range = $"'{tab.Replace("'", "''")}'";
        await Call(() => Service.Spreadsheets.Values.Clear(new ClearValuesRequest(), id, range).ExecuteAsync(ct));
        var upd = Service.Spreadsheets.Values.Update(new ValueRange { Values = values.Select(r => (IList<object>)r.Select(c => c ?? "").ToList()).ToList() }, id, range + "!A1");
        upd.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
        await Call(() => upd.ExecuteAsync(ct));
        return $"https://docs.google.com/spreadsheets/d/{id}/edit#gid={sheetId}";
    }

    private async Task<T> Call<T>(Func<Task<T>> f)
    {
        try { return await f(); }
        catch (GoogleApiException e) when (e.HttpStatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
        {
            throw new DomainException($"Không truy cập được Google Sheet. Kiểm tra đường dẫn và chia sẻ sheet cho {Status().ServiceAccountEmail} với quyền Người chỉnh sửa (Editor).");
        }
        catch (GoogleApiException e) when (e.HttpStatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            throw new DomainException("Google Sheets từ chối yêu cầu: " + (e.Error?.Message ?? e.Message));
        }
    }
}
