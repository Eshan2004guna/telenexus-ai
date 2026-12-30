namespace TeleNexus.Domain.Entities;

public sealed class WorkOrderNote
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkOrderId { get; set; }

    public Guid AuthorUserId { get; set; }

    public string Note { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;
}
