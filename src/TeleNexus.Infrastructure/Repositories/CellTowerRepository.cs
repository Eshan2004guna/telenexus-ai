using Microsoft.EntityFrameworkCore;
using TeleNexus.Application.CellTowers;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;
using Npgsql;

namespace TeleNexus.Infrastructure.Repositories;

public class CellTowerRepository : ICellTowerRepository
{

    public async Task<CellTowerUpdateResult> UpdateAsync(
    CellTower tower,
    CancellationToken cancellationToken = default)
{
    _context.CellTowers.Update(tower);

    try
    {
        await _context.SaveChangesAsync(cancellationToken);

        return CellTowerUpdateResult.Updated;
    }
    catch (DbUpdateConcurrencyException)
    {
        return CellTowerUpdateResult.NotFound;
    }
    catch (DbUpdateException exception) when (
        exception.InnerException is PostgresException postgres &&
        postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
        postgres.ConstraintName == "IX_cell_towers_TowerCode")
    {
        return CellTowerUpdateResult.DuplicateTowerCode;
    }
} 

    public async Task<bool> DeleteAsync(
    Guid id,
    CancellationToken cancellationToken = default)
{
    var deletedCount = await _context.CellTowers
        .Where(tower => tower.Id == id)
        .ExecuteDeleteAsync(cancellationToken);

    return deletedCount > 0;
}
    private readonly TeleNexusDbContext _context;

    public CellTowerRepository(TeleNexusDbContext context)
    {
        _context = context;
    }

    public async Task<bool> TryAddAsync(
    CellTower tower,
    CancellationToken cancellationToken = default)
{
    _context.CellTowers.Add(tower);

    try
    {
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
    catch (DbUpdateException exception) when (
        exception.InnerException is PostgresException postgres &&
        postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
        postgres.ConstraintName == "IX_cell_towers_TowerCode")
    {
        return false;
    }
}

   public async Task<PagedResult<CellTower>> GetPagedAsync(
    CellTowerQuery query,
    CancellationToken cancellationToken = default)
{
    var towers = _context.CellTowers
        .AsNoTracking()
        .AsQueryable();

    if (!string.IsNullOrWhiteSpace(query.Search))
    {
        var search = query.Search.Trim().ToLowerInvariant();

        towers = towers.Where(tower =>
            tower.Name.ToLower().Contains(search) ||
            tower.TowerCode.ToLower().Contains(search));
    }

    if (!string.IsNullOrWhiteSpace(query.Region))
    {
        var region = query.Region.Trim().ToLowerInvariant();

        towers = towers.Where(tower =>
            tower.Region.ToLower() == region);
    }

    if (!string.IsNullOrWhiteSpace(query.Status))
    {
        towers = towers.Where(tower =>
            tower.Status == query.Status);
    }

    var totalCount = await towers.CountAsync(
        cancellationToken);

    var items = await towers
        .OrderBy(tower => tower.TowerCode)
        .Skip((query.Page - 1) * query.PageSize)
        .Take(query.PageSize)
        .ToListAsync(cancellationToken);

    return new PagedResult<CellTower>(
        items,
        query.Page,
        query.PageSize,
        totalCount
    );
}
    public async Task<CellTower?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.CellTowers
            .AsNoTracking()
            .FirstOrDefaultAsync(
                tower => tower.Id == id,
                cancellationToken);
    }
}