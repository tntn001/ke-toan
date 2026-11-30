using System.Text.Json;
using KeToan.Api.Auth;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace KeToan.Api.Data;

/// <summary>
/// Sets timestamps and writes an append-only audit row for every change to an <see cref="IAudited"/> entity,
/// in the same transaction as the change itself.
/// </summary>
public class AuditInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> Redacted = ["PasswordHash", "TokenHash"];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (eventData.Context is { } ctx) Apply(ctx);
        return base.SavingChangesAsync(eventData, result, ct);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } ctx) Apply(ctx);
        return base.SavingChanges(eventData, result);
    }

    private void Apply(DbContext ctx)
    {
        var now = clock.GetUtcNow();
        var logs = new List<AuditLog>();
        foreach (var entry in ctx.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is IHasTimestamps ts)
            {
                if (entry.State == EntityState.Added) { ts.CreatedAt = now; ts.UpdatedAt = now; }
                else if (entry.State == EntityState.Modified) ts.UpdatedAt = now;
            }
            if (entry.Entity is not IAudited) continue;
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            logs.Add(new AuditLog
            {
                At = now,
                UserId = currentUser.UserId,
                Username = currentUser.Username,
                Action = entry.State switch
                {
                    EntityState.Added => "Created",
                    EntityState.Deleted => "Deleted",
                    _ => "Updated",
                },
                Entity = entry.Metadata.ClrType.Name,
                EntityId = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey())?.CurrentValue?.ToString(),
                Changes = Diff(entry),
            });
        }
        if (logs.Count > 0) ctx.Set<AuditLog>().AddRange(logs);
    }

    private static string? Diff(EntityEntry entry)
    {
        var d = new Dictionary<string, object?[]>();
        foreach (var p in entry.Properties)
        {
            var name = p.Metadata.Name;
            if (name is "CreatedAt" or "UpdatedAt") continue;
            object? before = entry.State == EntityState.Added ? null : p.OriginalValue;
            object? after = entry.State == EntityState.Deleted ? null : p.CurrentValue;
            if (entry.State == EntityState.Modified && !p.IsModified) continue;
            if (Equals(before, after)) continue;
            if (Redacted.Contains(name)) { before = before is null ? null : "***"; after = after is null ? null : "***"; }
            d[name] = [before, after];
        }
        return d.Count == 0 ? null : JsonSerializer.Serialize(d);
    }
}
