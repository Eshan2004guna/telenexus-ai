using System.ComponentModel.DataAnnotations;

namespace TeleNexus.Application.CellTowers;

public class CellTowerQuery
{
    [StringLength(150)]
    public string? Search { get; set; }

    [StringLength(100)]
    public string? Region { get; set; }

    [RegularExpression("^(Operational|Degraded|Offline|Unknown)$")]
    public string? Status { get; set; }

    [Range(1, 1000000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}