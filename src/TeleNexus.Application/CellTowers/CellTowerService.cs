using TeleNexus.Domain.Entities;

namespace TeleNexus.Application.CellTowers;

public class CellTowerService
{
    private readonly ICellTowerRepository _repository;

    public CellTowerService(ICellTowerRepository repository)
    {
        _repository = repository;
    }
public async Task<PagedResult<CellTowerDto>> GetPagedAsync(
    CellTowerQuery query,
    CancellationToken cancellationToken = default)
{
    var result = await _repository.GetPagedAsync(
        query, cancellationToken);

    return new PagedResult<CellTowerDto>(
        result.Items.Select(MapToDto).ToArray(),
        result.Page,
        result.PageSize,
        result.TotalCount
    );
}

    public async Task<CellTowerDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var tower = await _repository.GetByIdAsync(
            id, cancellationToken);

        return tower is null ? null : MapToDto(tower);
    }


public async Task<CellTowerDto?> CreateAsync(
    CreateCellTowerRequest request,
    CancellationToken cancellationToken = default)
{
    var tower = new CellTower
    {
        Id = Guid.NewGuid(),
        TowerCode = request.TowerCode.Trim().ToUpperInvariant(),
        Name = request.Name.Trim(),
        Region = request.Region.Trim(),

        Latitude = Math.Round(
            request.Latitude ?? throw new ArgumentException(
                "Latitude is required."), 6),

        Longitude = Math.Round(
            request.Longitude ?? throw new ArgumentException(
                "Longitude is required."), 6),

        Technology = request.Technology.Trim(),
        Status = request.Status,
        CreatedAt = DateTime.UtcNow
    };

    var created = await _repository.TryAddAsync(
        tower, cancellationToken);

    return created ? MapToDto(tower) : null;
}    


    public async Task<(CellTowerUpdateResult Result, CellTowerDto? Tower)>
    UpdateAsync(
        Guid id,
        CreateCellTowerRequest request,
        CancellationToken cancellationToken = default)
{
    var tower = await _repository.GetByIdAsync(
        id, cancellationToken);

    if (tower is null)
    {
        return (CellTowerUpdateResult.NotFound, null);
    }

    tower.TowerCode = request.TowerCode.Trim().ToUpperInvariant();
    tower.Name = request.Name.Trim();
    tower.Region = request.Region.Trim();

    tower.Latitude = Math.Round(
        request.Latitude ?? throw new ArgumentException(
            "Latitude is required."), 6);

    tower.Longitude = Math.Round(
        request.Longitude ?? throw new ArgumentException(
            "Longitude is required."), 6);

    tower.Technology = request.Technology.Trim();
    tower.Status = request.Status;

    var result = await _repository.UpdateAsync(
        tower, cancellationToken);

    return (
        result,
        result == CellTowerUpdateResult.Updated
            ? MapToDto(tower)
            : null
    );
}

public Task<bool> DeleteAsync(
    Guid id,
    CancellationToken cancellationToken = default)
{
    return _repository.DeleteAsync(
        id, cancellationToken);
}
    private static CellTowerDto MapToDto(CellTower tower)
    {
        return new CellTowerDto(
            tower.Id,
            tower.TowerCode,
            tower.Name,
            tower.Region,
            tower.Latitude,
            tower.Longitude,
            tower.Technology,
            tower.Status,
            tower.CreatedAt
        );
    }
}