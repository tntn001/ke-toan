namespace KeToan.Api.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "ke-toan";
    public string Audience { get; set; } = "ke-toan-client";
    /// <summary>HMAC key, at least 32 characters. Must come from env var Jwt__Key, never from source.</summary>
    public string Key { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 30;
    public int RefreshTokenDays { get; set; } = 14;
    public int MaxFailedLogins { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
}
