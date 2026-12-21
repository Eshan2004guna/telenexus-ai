using System.ComponentModel.DataAnnotations;

namespace TeleNexus.Application.CellTowers;

public class CreateCellTowerRequest
{
    [Required]
    [StringLength(50)]
    [RegularExpression(@"^[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*$")]
    public string TowerCode { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Region { get; set; } = string.Empty;

    [Required]
    [Range(typeof(decimal), "-90", "90")]
    public decimal? Latitude { get; set; }

    [Required]
    [Range(typeof(decimal), "-180", "180")]
    public decimal? Longitude { get; set; }

    [Required]
    [StringLength(50)]
    public string Technology { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(Operational|Degraded|Offline|Unknown)$")]
    public string Status { get; set; } = "Unknown";
}