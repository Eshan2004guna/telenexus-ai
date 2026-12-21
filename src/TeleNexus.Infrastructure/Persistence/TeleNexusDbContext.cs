using Microsoft.EntityFrameworkCore;
using TeleNexus.Domain.Entities;

namespace TeleNexus.Infrastructure.Persistence;

public class TeleNexusDbContext : DbContext
{
    public TeleNexusDbContext(
        DbContextOptions<TeleNexusDbContext> options)
        : base(options)
    {
    }

    public DbSet<CellTower> CellTowers => Set<CellTower>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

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
    }
}