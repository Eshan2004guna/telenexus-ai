using Microsoft.EntityFrameworkCore;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Infrastructure.NetworkMonitoring;

public sealed class NetworkMonitoringRepository :
    INetworkMonitoringRepository
{
    private readonly TeleNexusDbContext _dbContext;

    public NetworkMonitoringRepository(
        TeleNexusDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task SyncTopologyAsync(
        IReadOnlyList<CellTower> towers,
        CancellationToken cancellationToken = default)
    {
        var existingNodes = await _dbContext.NetworkNodes
            .ToListAsync(cancellationToken);

        var nodesByKey = existingNodes
            .ToDictionary(node => node.Key);

        var desiredTowerIds = towers
            .Select(tower => tower.Id)
            .ToHashSet();

        var desiredNodes = new Dictionary<
            Guid,
            NetworkNode>();

        foreach (var tower in towers)
        {
            var key = $"tower:{tower.Id:N}";

            if (!nodesByKey.TryGetValue(
                    key,
                    out var node))
            {
                node = new NetworkNode
                {
                    Id = Guid.NewGuid(),
                    Key = key,
                    TowerId = tower.Id
                };

                _dbContext.NetworkNodes.Add(node);
            }

            node.Name = tower.Name;
            node.Region = tower.Region;
            node.Latitude = tower.Latitude;
            node.Longitude = tower.Longitude;
            node.Technology = tower.Technology;
            node.HealthState = tower.Status;
            node.IsSimulated = true;
            node.LastSeenAtUtc = DateTime.UtcNow;

            desiredNodes[tower.Id] = node;
        }

        var staleNodes = existingNodes
            .Where(node =>
                node.IsSimulated &&
                node.TowerId.HasValue &&
                !desiredTowerIds.Contains(
                    node.TowerId.Value))
            .ToArray();

        var staleNodeIds = staleNodes
            .Select(node => node.Id)
            .ToHashSet();

        var existingLinks = await _dbContext.NetworkLinks
            .ToListAsync(cancellationToken);

        var staleLinks = existingLinks
            .Where(link =>
                link.IsSimulated &&
                (
                    staleNodeIds.Contains(
                        link.SourceNodeId) ||
                    staleNodeIds.Contains(
                        link.TargetNodeId)
                ))
            .ToArray();

        _dbContext.NetworkLinks.RemoveRange(
            staleLinks);

        _dbContext.NetworkNodes.RemoveRange(
            staleNodes);

        var desiredLinks = BuildLinks(
            towers,
            desiredNodes);

        var linksByKey = existingLinks
            .Where(link =>
                !staleLinks.Contains(link))
            .ToDictionary(link => link.Key);

        foreach (var desiredLink in desiredLinks)
        {
            if (linksByKey.TryGetValue(
                    desiredLink.Key,
                    out var existingLink))
            {
                existingLink.Name = desiredLink.Name;
                existingLink.SourceNodeId =
                    desiredLink.SourceNodeId;
                existingLink.TargetNodeId =
                    desiredLink.TargetNodeId;
                existingLink.CapacityMbps =
                    desiredLink.CapacityMbps;
                existingLink.IsSimulated = true;
                existingLink.UpdatedAtUtc =
                    DateTime.UtcNow;
            }
            else
            {
                _dbContext.NetworkLinks.Add(
                    desiredLink);
            }
        }

        var desiredLinkKeys = desiredLinks
            .Select(link => link.Key)
            .ToHashSet();

        var obsoleteLinks = existingLinks
            .Where(link =>
                link.IsSimulated &&
                !desiredLinkKeys.Contains(link.Key))
            .Where(link =>
                !staleLinks.Contains(link))
            .ToArray();

        _dbContext.NetworkLinks.RemoveRange(
            obsoleteLinks);

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task SaveTelemetryAsync(
        IReadOnlyList<TowerTelemetry> telemetry,
        HealthThresholdOptions thresholds,
        CancellationToken cancellationToken = default)
    {
        if (telemetry.Count == 0)
        {
            return;
        }

        _dbContext.TowerTelemetry.AddRange(telemetry);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        var towerIds = telemetry
            .Select(item => item.TowerId)
            .Distinct()
            .ToArray();

        var latest = await GetLatestTelemetryRows(
                towerIds,
                cancellationToken)
            .ToDictionaryAsync(
                item => item.TowerId,
                cancellationToken);

        var nodes = await _dbContext.NetworkNodes
            .AsTracking()
            .Where(node =>
                node.TowerId.HasValue &&
                towerIds.Contains(
                    node.TowerId.Value))
            .ToListAsync(cancellationToken);

        var links = await _dbContext.NetworkLinks
            .AsTracking()
            .Where(link => link.IsSimulated)
            .ToListAsync(cancellationToken);

        var nodesById = nodes.ToDictionary(
            node => node.Id);

        foreach (var node in nodes)
        {
            if (node.TowerId.HasValue &&
                latest.TryGetValue(
                    node.TowerId.Value,
                    out var item))
            {
                node.HealthState =
                    item.HealthState;

                node.LastSeenAtUtc =
                    item.TimestampUtc;
            }
        }

        foreach (var link in links)
        {
            var sourceTowerId =
                nodesById.TryGetValue(
                    link.SourceNodeId,
                    out var sourceNode)
                    ? sourceNode.TowerId
                    : null;

            var targetTowerId =
                nodesById.TryGetValue(
                    link.TargetNodeId,
                    out var targetNode)
                    ? targetNode.TowerId
                    : null;

            var utilizations = new List<decimal>();

            if (sourceTowerId.HasValue &&
                latest.TryGetValue(
                    sourceTowerId.Value,
                    out var sourceTelemetry))
            {
                utilizations.Add(
                    sourceTelemetry
                        .NetworkUtilizationPercent);
            }

            if (targetTowerId.HasValue &&
                latest.TryGetValue(
                    targetTowerId.Value,
                    out var targetTelemetry))
            {
                utilizations.Add(
                    targetTelemetry
                        .NetworkUtilizationPercent);
            }

            link.UtilizationPercent =
                utilizations.Count == 0
                    ? 0
                    : Math.Round(
                        utilizations.Average(),
                        2);

            link.HealthState =
                link.UtilizationPercent >=
                    thresholds
                        .LinkOfflineUtilizationPercent
                    ? "Offline"
                    : link.UtilizationPercent >=
                        thresholds
                            .LinkDegradedUtilizationPercent
                        ? "Degraded"
                        : "Operational";

            link.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task<int> PruneTelemetryAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.TowerTelemetry
            .Where(item =>
                item.TimestampUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<CurrentNetworkMetricsDto>
        GetCurrentMetricsAsync(
            CancellationToken cancellationToken = default)
    {
        var rows = await (
            from telemetry in GetLatestTelemetryRows(
                null,
                cancellationToken)

            join tower in _dbContext.CellTowers
                .AsNoTracking()

            on telemetry.TowerId equals tower.Id

            orderby telemetry.TimestampUtc descending

            select new
            {
                Telemetry = telemetry,
                tower.TowerCode,
                tower.Name,
                tower.Region,
                tower.Technology
            }
        ).ToListAsync(cancellationToken);

        var items = rows
            .Select(row =>
                MapTelemetry(
                    row.Telemetry,
                    row.TowerCode,
                    row.Name,
                    row.Region,
                    row.Technology))
            .ToArray();

        return new CurrentNetworkMetricsDto(
            items.Length == 0
                ? DateTime.UtcNow
                : items.Max(item =>
                    item.TimestampUtc),
            items);
    }

    public async Task<TelemetryHistoryPage> GetHistoryAsync(
        Guid towerId,
        TelemetryHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var telemetry = _dbContext.TowerTelemetry
            .AsNoTracking()
            .Where(item =>
                item.TowerId == towerId);

        if (query.FromUtc.HasValue)
        {
            telemetry = telemetry.Where(item =>
                item.TimestampUtc >=
                query.FromUtc.Value);
        }

        if (query.ToUtc.HasValue)
        {
            telemetry = telemetry.Where(item =>
                item.TimestampUtc <=
                query.ToUtc.Value);
        }

        var totalCount = await telemetry.CountAsync(
            cancellationToken);

        var rows = await (
            from item in telemetry

            join tower in _dbContext.CellTowers
                .AsNoTracking()

            on item.TowerId equals tower.Id

            orderby item.TimestampUtc descending

            select new
            {
                item,
                tower.TowerCode,
                tower.Name,
                tower.Region,
                tower.Technology
            }
        )
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row =>
                MapTelemetry(
                    row.item,
                    row.TowerCode,
                    row.Name,
                    row.Region,
                    row.Technology))
            .ToArray();

        return new TelemetryHistoryPage(
            items,
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<NetworkTopologyDto> GetTopologyAsync(
        CancellationToken cancellationToken = default)
    {
        var nodes = await _dbContext.NetworkNodes
            .AsNoTracking()
            .OrderBy(node => node.Name)
            .Select(node => new NetworkNodeDto(
                node.Id,
                node.Key,
                node.Name,
                node.Region,
                node.Latitude,
                node.Longitude,
                node.Technology,
                node.HealthState,
                node.TowerId,
                node.IsSimulated))
            .ToListAsync(cancellationToken);

        var links = await _dbContext.NetworkLinks
            .AsNoTracking()
            .OrderBy(link => link.Name)
            .Select(link => new NetworkLinkDto(
                link.Id,
                link.Key,
                link.Name,
                link.SourceNodeId,
                link.TargetNodeId,
                link.CapacityMbps,
                link.UtilizationPercent,
                link.HealthState,
                link.IsSimulated))
            .ToListAsync(cancellationToken);

        return new NetworkTopologyDto(
            nodes,
            links,
            true);
    }

    public async Task<IReadOnlyList<RegionalKpiDto>>
        GetRegionalKpisAsync(
            CancellationToken cancellationToken = default)
    {
        var current = await GetCurrentMetricsAsync(
            cancellationToken);

        return current.Towers
            .GroupBy(item => item.Region)
            .Select(group =>
            {
                var healthState =
                    group.Any(item =>
                        item.HealthState == "Offline")
                        ? "Offline"
                        : group.Any(item =>
                            item.HealthState == "Degraded")
                            ? "Degraded"
                            : group.Any(item =>
                                item.HealthState == "Operational")
                                ? "Operational"
                                : "Unknown";

                return new RegionalKpiDto(
                    group.Key,
                    group.Count(),
                    Math.Round(
                        group.Average(item =>
                            item.LatencyMs),
                        2),
                    Math.Round(
                        group.Average(item =>
                            item.PacketLossPercent),
                        2),
                    Math.Round(
                        group.Average(item =>
                            item.DownloadMbps),
                        2),
                    Math.Round(
                        group.Average(item =>
                            item.UploadMbps),
                        2),
                    Math.Round(
                        group.Average(item =>
                            item.NetworkUtilizationPercent),
                        2),
                    Math.Round(
                        group.Average(item =>
                            item.AvailabilityPercent),
                        2),
                    group.Sum(item =>
                        item.ConnectedDeviceCount),
                    healthState,
                    true);
            })
            .OrderBy(item => item.Region)
            .ToArray();
    }

    public async Task<NetworkHealthSummaryDto>
        GetHealthSummaryAsync(
            CancellationToken cancellationToken = default)
    {
        var current = await GetCurrentMetricsAsync(
            cancellationToken);

        var totalTowers = await _dbContext.CellTowers
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var operational =
            current.Towers.Count(item =>
                item.HealthState == "Operational");

        var degraded =
            current.Towers.Count(item =>
                item.HealthState == "Degraded");

        var offline =
            current.Towers.Count(item =>
                item.HealthState == "Offline");

        var unknown =
            totalTowers -
            operational -
            degraded -
            offline;

        return new NetworkHealthSummaryDto(
            totalTowers,
            operational,
            degraded,
            offline,
            Math.Max(0, unknown),
            current.Towers.Count == 0
                ? 0
                : Math.Round(
                    current.Towers.Average(item =>
                        item.AvailabilityPercent),
                    2),
            current.Towers.Count == 0
                ? 0
                : Math.Round(
                    current.Towers.Average(item =>
                        item.NetworkUtilizationPercent),
                    2),
            true);
    }

    private IQueryable<TowerTelemetry>
        GetLatestTelemetryRows(
            Guid[]? towerIds,
            CancellationToken cancellationToken)
    {
        var telemetry = _dbContext.TowerTelemetry
            .AsNoTracking();

        if (towerIds is not null)
        {
            telemetry = telemetry.Where(item =>
                towerIds.Contains(item.TowerId));
        }

        var latestTimes = telemetry
            .GroupBy(item => item.TowerId)
            .Select(group => new
            {
                TowerId = group.Key,
                TimestampUtc = group.Max(item =>
                    item.TimestampUtc)
            });

        return
            from item in telemetry
            join latest in latestTimes
                on new
                {
                    item.TowerId,
                    item.TimestampUtc
                }
                equals new
                {
                    latest.TowerId,
                    latest.TimestampUtc
                }
            select item;
    }

    private static TowerTelemetryDto MapTelemetry(
        TowerTelemetry item,
        string towerCode,
        string towerName,
        string region,
        string technology)
    {
        return new TowerTelemetryDto(
            item.Id,
            item.TowerId,
            towerCode,
            towerName,
            region,
            technology,
            item.TimestampUtc,
            item.LatencyMs,
            item.PacketLossPercent,
            item.DownloadMbps,
            item.UploadMbps,
            item.RsrpDbm,
            item.RsrqDb,
            item.SinrDb,
            item.NetworkUtilizationPercent,
            item.ConnectedDeviceCount,
            item.AvailabilityPercent,
            item.HealthState,
            item.IsSimulated);
    }

    private static IReadOnlyList<NetworkLink>
        BuildLinks(
            IReadOnlyList<CellTower> towers,
            IReadOnlyDictionary<
                Guid,
                NetworkNode> nodes)
    {
        var links = new List<NetworkLink>();

        foreach (var regionGroup in towers
                     .GroupBy(tower => tower.Region)
                     .OrderBy(group => group.Key))
        {
            var regionTowers = regionGroup
                .OrderBy(tower => tower.TowerCode)
                .ToArray();

            for (var index = 0;
                 index < regionTowers.Length - 1;
                 index++)
            {
                var sourceTower =
                    regionTowers[index];

                var targetTower =
                    regionTowers[index + 1];

                var sourceNode =
                    nodes[sourceTower.Id];

                var targetNode =
                    nodes[targetTower.Id];

                var sourceKey =
                    sourceTower.Id.ToString("N");

                var targetKey =
                    targetTower.Id.ToString("N");

                links.Add(new NetworkLink
                {
                    Id = Guid.NewGuid(),
                    Key =
                        $"backhaul:{sourceKey}:{targetKey}",
                    Name =
                        $"{sourceTower.TowerCode} ↔ " +
                        $"{targetTower.TowerCode}",
                    SourceNodeId = sourceNode.Id,
                    TargetNodeId = targetNode.Id,
                    CapacityMbps =
                        ResolveCapacityMbps(
                            sourceTower.Technology,
                            targetTower.Technology),
                    UtilizationPercent = 0,
                    HealthState = "Unknown",
                    IsSimulated = true,
                    CreatedAtUtc = DateTime.UtcNow,
                    UpdatedAtUtc = DateTime.UtcNow
                });
            }
        }

        return links;
    }

    private static decimal ResolveCapacityMbps(
        string sourceTechnology,
        string targetTechnology)
    {
        var source = ResolveTechnologyCapacity(
            sourceTechnology);

        var target = ResolveTechnologyCapacity(
            targetTechnology);

        return Math.Min(source, target);
    }

    private static decimal ResolveTechnologyCapacity(
        string technology)
    {
        var normalized = technology
            .Trim()
            .ToUpperInvariant();

        if (normalized.Contains("5G"))
        {
            return 1000m;
        }

        if (normalized.Contains("4G"))
        {
            return 500m;
        }

        if (normalized.Contains("3G"))
        {
            return 100m;
        }

        return 20m;
    }
}
