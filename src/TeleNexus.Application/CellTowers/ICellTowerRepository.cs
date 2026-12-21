using TeleNexus.Domain.Entities;

namespace TeleNexus.Application.CellTowers;

public interface ICellTowerRepository
{ 

    Task<CellTowerUpdateResult> UpdateAsync(
    CellTower tower,
    CancellationToken cancellationToken = default);

Task<bool> DeleteAsync(
    Guid id,
    CancellationToken cancellationToken = default);
    Task<PagedResult<CellTower>> GetPagedAsync(
    CellTowerQuery query,
    CancellationToken cancellationToken = default);

    Task<CellTower?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> TryAddAsync(
        CellTower tower,
        CancellationToken cancellationToken = default);
}