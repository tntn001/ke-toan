using System.Text.Json.Serialization;
using KeToan.Api.Auth;
using KeToan.Api.Data;
using KeToan.Api.Infrastructure;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAppAuth(config);
builder.Services.AddScoped<AuditInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseNpgsql(config.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Thiếu ConnectionStrings__Default"))
     .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<KeToan.Api.Accounting.VoucherService>();
builder.Services.AddScoped<KeToan.Api.Accounting.VoucherImport>();
builder.Services.AddScoped<KeToan.Api.Fx.FxService>();
builder.Services.Configure<KeToan.Api.Ocr.OcrOptions>(builder.Configuration.GetSection("Ocr"));
builder.Services.AddSingleton<KeToan.Api.Ocr.OcrService>();
builder.Services.Configure<KeToan.Api.Infrastructure.GoogleOptions>(builder.Configuration.GetSection("Google"));
builder.Services.AddSingleton<KeToan.Api.Infrastructure.IGoogleSheets, KeToan.Api.Infrastructure.GoogleSheetsService>();
builder.Services.AddScoped<KeToan.Api.Accounting.LedgerService>();
builder.Services.AddScoped<KeToan.Api.Accounting.ClosingService>();
builder.Services.AddScoped<KeToan.Api.Invoices.InvoiceService>();
builder.Services.AddScoped<KeToan.Api.Payroll.PayrollService>();
builder.Services.AddScoped<KeToan.Api.Assets.DepreciationService>();
builder.Services.AddScoped<KeToan.Api.Tax.VatService>();
builder.Services.AddScoped<KeToan.Api.Accounting.FinancialStatementService>();
builder.Services.AddExceptionHandler<ErrorHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();   // production: the built web client is served from wwwroot
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapFallbackToFile("index.html").AllowAnonymous();

// Lệnh khôi phục: dotnet KeToan.Api.dll reset-admin (đọc ADMIN_USERNAME, ADMIN_PASSWORD từ biến môi trường).
if (args.Contains("reset-admin"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    try
    {
        Console.WriteLine(await Seeder.ResetAdminAsync(scope.ServiceProvider, config));
        return 0;
    }
    catch (KeToan.Domain.Common.DomainException e)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

if (config.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await Seeder.SeedAsync(scope.ServiceProvider, app.Environment, config, app.Logger);
    await KeToan.Api.Accounting.AccountSeeder.SeedAsync(db);
    await KeToan.Api.Payroll.ParamSeeder.SeedAsync(db);
    await KeToan.Api.Legal.LegalDocumentSeeder.SeedAsync(db);
}

app.Run();
return 0;

public partial class Program;
