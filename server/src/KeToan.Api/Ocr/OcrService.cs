using System.Diagnostics;
using KeToan.Domain.Common;

namespace KeToan.Api.Ocr;

public class OcrOptions
{
    public string TesseractPath { get; set; } = "tesseract";
    public string PdftoppmPath { get; set; } = "pdftoppm";
    public string Languages { get; set; } = "vie+eng";
    public int MaxPdfPages { get; set; } = 5;
    public int TimeoutSeconds { get; set; } = 120;
}

public record OcrStatus(bool Available, string? Version, List<string> Languages, bool PdfSupported, string? Error);

/// <summary>
/// OCR cục bộ bằng Tesseract (chạy trên máy chủ, không gửi ảnh ra ngoài). PDF được chuyển thành ảnh bằng pdftoppm (Poppler).
/// </summary>
public class OcrService(Microsoft.Extensions.Options.IOptions<OcrOptions> options, ILogger<OcrService> log)
{
    private readonly OcrOptions o = options.Value;
    private static readonly string[] ImageExt = [".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp", ".webp"];

    public static bool IsSupported(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() is var e && (e == ".pdf" || ImageExt.Contains(e));

    public async Task<OcrStatus> StatusAsync(CancellationToken ct)
    {
        try
        {
            var (_, version, _) = await RunAsync(o.TesseractPath, ["--version"], ct);
            var (_, langsOut, _) = await RunAsync(o.TesseractPath, ["--list-langs"], ct);
            var langs = langsOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1).ToList();
            bool pdf;
            try { pdf = (await RunAsync(o.PdftoppmPath, ["-v"], ct)).Code == 0; } catch { pdf = false; }
            var missing = o.Languages.Split('+').Where(l => !langs.Contains(l)).ToList();
            return new(missing.Count == 0, version.Split('\n').FirstOrDefault()?.Trim(), langs, pdf,
                missing.Count > 0 ? $"Thiếu dữ liệu ngôn ngữ Tesseract: {string.Join(", ", missing)}." : null);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new(false, null, [], false, "Chưa cài Tesseract OCR trên máy chủ hoặc sai đường dẫn (Ocr__TesseractPath).");
        }
    }

    /// <summary>Nhận dạng chữ trong ảnh hoặc PDF. Trả về văn bản các trang nối nhau.</summary>
    public async Task<string> RecognizeAsync(Stream content, string fileName, CancellationToken ct)
    {
        if (!IsSupported(fileName)) throw new DomainException("Chỉ nhận ảnh (PNG, JPG, TIFF, BMP, WEBP) hoặc PDF.");
        var dir = Directory.CreateTempSubdirectory("ketoan-ocr-");
        try
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var input = Path.Combine(dir.FullName, "input" + ext);
            await using (var fs = File.Create(input)) await content.CopyToAsync(fs, ct);

            var images = new List<string>();
            if (ext == ".pdf")
            {
                var (code, _, err) = await RunAsync(o.PdftoppmPath, ["-r", "300", "-png", "-f", "1", "-l", o.MaxPdfPages.ToString(), input, Path.Combine(dir.FullName, "page")], ct);
                if (code != 0) throw new DomainException("Không đọc được file PDF. " + Trim(err));
                images.AddRange(Directory.GetFiles(dir.FullName, "page*.png").Order());
                if (images.Count == 0) throw new DomainException("File PDF không có trang nào.");
            }
            else images.Add(input);

            var pages = new List<string>();
            foreach (var img in images)
            {
                // --psm 4: một cột văn bản có kích thước thay đổi; hợp với bố cục hóa đơn hơn chế độ mặc định.
                var (code, text, err) = await RunAsync(o.TesseractPath, [img, "stdout", "-l", o.Languages, "--psm", "4"], ct);
                if (code != 0) throw new DomainException("OCR lỗi: " + Trim(err));
                pages.Add(text);
            }
            return string.Join("\n\f\n", pages).Trim();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception)
        {
            throw new DomainException("Chưa cài Tesseract OCR / Poppler trên máy chủ. Xem hướng dẫn \"Nhận dạng chứng từ\".");
        }
        finally
        {
            try { dir.Delete(true); } catch (IOException ex) { log.LogWarning(ex, "Không xóa được thư mục tạm OCR"); }
        }
    }

    private static string Trim(string s) => s.Length > 300 ? s[..300] : s.Trim();

    private async Task<(int Code, string Out, string Err)> RunAsync(string file, string[] args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["OMP_THREAD_LIMIT"] = "1";
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Không chạy được " + file);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));
        var stdout = p.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = p.StandardError.ReadToEndAsync(timeout.Token);
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch (InvalidOperationException) { }
            if (ct.IsCancellationRequested) throw;
            throw new DomainException("Nhận dạng quá lâu, đã dừng. Thử ảnh nhỏ hơn hoặc ít trang hơn.");
        }
        return (p.ExitCode, await stdout, await stderr);
    }
}
