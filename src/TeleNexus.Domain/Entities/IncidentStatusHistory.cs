namespace TeleNexus.Domain.Entities;

public sealed class IncidentStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid IncidentId { get; set; }

    public string? FromStatus { get; set; }

    public string ToStatus { get; set; } = string.Empty;

    public Guid ChangedByUserId { get; set; }

    public DateTime ChangedAtUtc { get; set; } =
        DateTime.UtcNow;

    public string? Note { get; set; }
}
