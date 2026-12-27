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
    }
}