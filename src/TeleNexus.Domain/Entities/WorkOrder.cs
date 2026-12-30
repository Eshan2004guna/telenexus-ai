namespace TeleNexus.Domain.Entities;

public sealed class WorkOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid IncidentId { get; set; }

    public Guid TowerId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Priority { get; set; } = "Medium";

    public string Status { get; set; } = "Open";

    public Guid? AssignedEngineerId { get; set; }

    public DateTime? DueAtUtc { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime? AssignedAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public Guid Version { get; set; } = Guid.NewGuid();
}
