namespace TeleNexus.Domain.Entities;

public sealed class Incident
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TowerId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Severity { get; set; } = "Low";

    public string Status { get; set; } = "Open";

    public string Source { get; set; } = "Manual";

    public bool IsSimulated { get; set; }

    public DateTime OpenedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime? AcknowledgedAtUtc { get; set; }

    public DateTime? InvestigatingAtUtc { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }

    public DateTime? RecoveryStartedAtUtc { get; set; }

    public DateTime? LastTelemetryAtUtc { get; set; }

    public Guid? AcknowledgedByUserId { get; set; }

    public Guid? ResolvedByUserId { get; set; }

    public Guid? ClosedByUserId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTime UpdatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public Guid Version { get; set; } = Guid.NewGuid();
}
