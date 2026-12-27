namespace TeleNexus.Infrastructure.Identity;

public sealed class AuditLogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime OccurredAtUtc { get; set; } =
        DateTime.UtcNow;

    public Guid ActorUserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public Guid TargetUserId { get; set; }

    public string? TargetEmail { get; set; }

    public string Details { get; set; } = string.Empty;
}
