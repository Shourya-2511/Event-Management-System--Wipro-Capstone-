namespace EventManagement.Domain.Common;

/// <summary>
/// Base type for all aggregate roots / entities. Uses a GUID key so IDs can be
/// generated in the domain without a round-trip to the database.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();

    public DateTime CreatedAt { get; protected set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; protected set; }

    protected void Touch(DateTime utcNow) => UpdatedAt = utcNow;
}
