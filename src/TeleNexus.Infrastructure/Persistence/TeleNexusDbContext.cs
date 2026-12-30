using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Identity;

namespace TeleNexus.Infrastructure.Persistence;

public class TeleNexusDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public TeleNexusDbContext(
        DbContextOptions<TeleNexusDbContext> options)
        : base(options)
    {
    }

    public DbSet<CellTower> CellTowers => Set<CellTower>();

    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AuditLogEntry> AuditLogEntries =>
        Set<AuditLogEntry>();

    public DbSet<NetworkNode> NetworkNodes =>
        Set<NetworkNode>();

    public DbSet<NetworkLink> NetworkLinks =>
        Set<NetworkLink>();

    public DbSet<TowerTelemetry> TowerTelemetry =>
        Set<TowerTelemetry>();

    public DbSet<Incident> Incidents =>
        Set<Incident>();

    public DbSet<IncidentStatusHistory>
        IncidentStatusHistories =>
        Set<IncidentStatusHistory>();

    public DbSet<WorkOrder> WorkOrders =>
        Set<WorkOrder>();

    public DbSet<WorkOrderStatusHistory>
        WorkOrderStatusHistories =>
        Set<WorkOrderStatusHistory>();

    public DbSet<WorkOrderNote> WorkOrderNotes =>
        Set<WorkOrderNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cell tower configuration
        modelBuilder.Entity<CellTower>(entity =>
        {
            entity.ToTable("cell_towers");

            entity.HasKey(t => t.Id);

            entity.HasIndex(t => t.TowerCode)
                .IsUnique();

            entity.Property(t => t.TowerCode)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(t => t.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(t => t.Region)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(t => t.Latitude)
                .HasPrecision(9, 6);

            entity.Property(t => t.Longitude)
                .HasPrecision(9, 6);

            entity.Property(t => t.Technology)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(t => t.Status)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(t => t.CreatedAt)
                .IsRequired();
        });

        // Application user configuration
        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.DisplayName)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(u => u.IsActive)
                .IsRequired();

            entity.Property(u => u.CreatedAtUtc)
                .IsRequired();

            entity.Property(u => u.LastLoginAtUtc)
                .IsRequired(false);
        });

        // Authentication session configuration
        modelBuilder.Entity<AuthSession>(entity =>
        {
            entity.ToTable("auth_sessions");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.SecurityStamp)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(s => s.CreatedAtUtc)
                .IsRequired();

            entity.Property(s => s.ExpiresAtUtc)
                .IsRequired();

            entity.Property(s => s.RevokedAtUtc)
                .IsRequired(false);

            entity.Property(s => s.Version)
                .IsRequired()
                .IsConcurrencyToken();

            entity.HasIndex(s => s.UserId);

            entity.HasIndex(s => s.ExpiresAtUtc);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Refresh token configuration
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("refresh_tokens");

            entity.HasKey(t => t.Id);

            entity.Property(t => t.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(t => t.CreatedAtUtc)
                .IsRequired();

            entity.Property(t => t.ConsumedAtUtc)
                .IsRequired(false);

            entity.HasIndex(t => t.TokenHash)
                .IsUnique();

            entity.HasIndex(t => t.SessionId);

            entity.HasOne<AuthSession>()
                .WithMany()
                .HasForeignKey(t => t.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLogEntry>(entity =>
        {
            entity.ToTable("audit_log_entries");

            entity.HasKey(entry => entry.Id);

            entity.Property(entry => entry.OccurredAtUtc)
                .IsRequired();

            entity.Property(entry => entry.ActorUserId)
                .IsRequired();

            entity.Property(entry => entry.Action)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(entry => entry.TargetUserId)
                .IsRequired();

            entity.Property(entry => entry.TargetEmail)
                .HasMaxLength(256);

            entity.Property(entry => entry.Details)
                .IsRequired()
                .HasMaxLength(2000);

            entity.HasIndex(entry => entry.OccurredAtUtc);

            entity.HasIndex(entry => entry.TargetUserId);
        });

        modelBuilder.Entity<NetworkNode>(entity =>
        {
            entity.ToTable("network_nodes");

            entity.HasKey(node => node.Id);

            entity.HasIndex(node => node.Key)
                .IsUnique();

            entity.HasIndex(node => node.TowerId);

            entity.Property(node => node.Key)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(node => node.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(node => node.Region)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(node => node.Technology)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(node => node.HealthState)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(node => node.Latitude)
                .HasPrecision(9, 6);

            entity.Property(node => node.Longitude)
                .HasPrecision(9, 6);

            entity.HasOne<CellTower>()
                .WithMany()
                .HasForeignKey(node => node.TowerId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<NetworkLink>(entity =>
        {
            entity.ToTable("network_links");

            entity.HasKey(link => link.Id);

            entity.HasIndex(link => link.Key)
                .IsUnique();

            entity.HasIndex(link => link.SourceNodeId);

            entity.HasIndex(link => link.TargetNodeId);

            entity.Property(link => link.Key)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(link => link.Name)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(link => link.CapacityMbps)
                .HasPrecision(12, 2);

            entity.Property(link => link.UtilizationPercent)
                .HasPrecision(5, 2);

            entity.Property(link => link.HealthState)
                .IsRequired()
                .HasMaxLength(30);

            entity.HasOne<NetworkNode>()
                .WithMany()
                .HasForeignKey(link => link.SourceNodeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<NetworkNode>()
                .WithMany()
                .HasForeignKey(link => link.TargetNodeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TowerTelemetry>(entity =>
        {
            entity.ToTable("tower_telemetry");

            entity.HasKey(item => item.Id);

            entity.HasIndex(item => new
            {
                item.TowerId,
                item.TimestampUtc
            });

            entity.Property(item => item.LatencyMs)
                .HasPrecision(10, 2);

            entity.Property(item =>
                    item.PacketLossPercent)
                .HasPrecision(5, 2);

            entity.Property(item =>
                    item.DownloadMbps)
                .HasPrecision(12, 2);

            entity.Property(item =>
                    item.UploadMbps)
                .HasPrecision(12, 2);

            entity.Property(item => item.RsrpDbm)
                .HasPrecision(6, 2);

            entity.Property(item => item.RsrqDb)
                .HasPrecision(6, 2);

            entity.Property(item => item.SinrDb)
                .HasPrecision(6, 2);

            entity.Property(item =>
                    item.NetworkUtilizationPercent)
                .HasPrecision(5, 2);

            entity.Property(item =>
                    item.AvailabilityPercent)
                .HasPrecision(5, 2);

            entity.Property(item => item.HealthState)
                .IsRequired()
                .HasMaxLength(30);

            entity.HasOne<CellTower>()
                .WithMany()
                .HasForeignKey(item => item.TowerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Incident>(entity =>
        {
            entity.ToTable("incidents");

            entity.HasKey(incident => incident.Id);

            entity.HasIndex(incident =>
                    incident.TowerId)
                .HasFilter(
                    "\"Status\" NOT IN ('Resolved', 'Closed')")
                .IsUnique();

            entity.HasIndex(incident =>
                    new
                    {
                        incident.Status,
                        incident.OpenedAtUtc
                    });

            entity.Property(incident =>
                    incident.Title)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(incident =>
                    incident.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(incident =>
                    incident.Severity)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(incident =>
                    incident.Status)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(incident =>
                    incident.Source)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(incident =>
                    incident.Version)
                .IsRequired()
                .IsConcurrencyToken();

            entity.HasOne<CellTower>()
                .WithMany()
                .HasForeignKey(incident =>
                    incident.TowerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IncidentStatusHistory>(
            entity =>
        {
            entity.ToTable(
                "incident_status_history");

            entity.HasKey(history => history.Id);

            entity.HasIndex(history =>
                new
                {
                    history.IncidentId,
                    history.ChangedAtUtc
                });

            entity.Property(history =>
                    history.FromStatus)
                .HasMaxLength(20);

            entity.Property(history =>
                    history.ToStatus)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(history =>
                    history.Note)
                .HasMaxLength(1000);

            entity.HasOne<Incident>()
                .WithMany()
                .HasForeignKey(history =>
                    history.IncidentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WorkOrder>(entity =>
        {
            entity.ToTable("work_orders");

            entity.HasKey(workOrder =>
                workOrder.Id);

            entity.HasIndex(workOrder =>
                    new
                    {
                        workOrder.Status,
                        workOrder.DueAtUtc
                    });

            entity.HasIndex(workOrder =>
                workOrder.AssignedEngineerId);

            entity.HasIndex(workOrder =>
                workOrder.IncidentId);

            entity.Property(workOrder =>
                    workOrder.Title)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(workOrder =>
                    workOrder.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(workOrder =>
                    workOrder.Priority)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(workOrder =>
                    workOrder.Status)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(workOrder =>
                    workOrder.Version)
                .IsRequired()
                .IsConcurrencyToken();

            entity.HasOne<Incident>()
                .WithMany()
                .HasForeignKey(workOrder =>
                    workOrder.IncidentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<CellTower>()
                .WithMany()
                .HasForeignKey(workOrder =>
                    workOrder.TowerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(workOrder =>
                    workOrder.AssignedEngineerId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<
            WorkOrderStatusHistory>(entity =>
        {
            entity.ToTable(
                "work_order_status_history");

            entity.HasKey(history => history.Id);

            entity.HasIndex(history =>
                new
                {
                    history.WorkOrderId,
                    history.ChangedAtUtc
                });

            entity.Property(history =>
                    history.FromStatus)
                .HasMaxLength(20);

            entity.Property(history =>
                    history.ToStatus)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(history =>
                    history.Note)
                .HasMaxLength(1000);

            entity.HasOne<WorkOrder>()
                .WithMany()
                .HasForeignKey(history =>
                    history.WorkOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WorkOrderNote>(
            entity =>
        {
            entity.ToTable("work_order_notes");

            entity.HasKey(note => note.Id);

            entity.HasIndex(note =>
                new
                {
                    note.WorkOrderId,
                    note.CreatedAtUtc
                });

            entity.Property(note =>
                    note.Note)
                .IsRequired()
                .HasMaxLength(2000);

            entity.HasOne<WorkOrder>()
                .WithMany()
                .HasForeignKey(note =>
                    note.WorkOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(note =>
                    note.AuthorUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}