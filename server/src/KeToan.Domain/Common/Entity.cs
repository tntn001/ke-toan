namespace KeToan.Domain.Common;

/// <summary>Base for persisted entities. Ids are GUID v7 (time-ordered).</summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
}

/// <summary>Marker: changes to this entity are written to the audit log.</summary>
public interface IAudited { }

public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Raised when a business rule is violated; mapped to HTTP 400/409 with a Vietnamese message.</summary>
public class DomainException(string message, string code = "domain_error") : Exception(message)
{
    public string Code { get; } = code;
}
