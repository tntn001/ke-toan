using KeToan.Domain.Common;

namespace KeToan.Domain.Identity;

public class User : Entity, IAudited, IHasTimestamps
{
    public required string Username { get; set; }
    public string PasswordHash { get; set; } = "";
    public required string FullName { get; set; }
    public Role Role { get; set; } = Role.Viewer;
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class RefreshToken : Entity
{
    public Guid UserId { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public required string Action { get; set; }   // Created | Updated | Deleted | Login | LoginFailed | Posted | Locked ...
    public required string Entity { get; set; }
    public string? EntityId { get; set; }
    public string? Changes { get; set; }          // JSON: { field: [before, after] }
}
