export type NetworkHealthState =
  | "Operational"
  | "Degraded"
  | "Offline"
  | "Unknown";

export interface TowerTelemetry {
  id: string;
  towerId: string;
  towerCode: string;
  towerName: string;
  region: string;
  technology: string;
  timestampUtc: string;
  latencyMs: number;
  packetLossPercent: number;
  downloadMbps: number;
  uploadMbps: number;
  rsrpDbm: number;
  rsrqDb: number;
  sinrDb: number;
  networkUtilizationPercent: number;
  connectedDeviceCount: number;
  availabilityPercent: number;
  healthState: NetworkHealthState;
  isSimulated: boolean;
}

export interface CurrentNetworkMetrics {
  generatedAtUtc: string;
  towers: TowerTelemetry[];
}

export interface NetworkNode {
  id: string;
  key: string;
  name: string;
  region: string;
  latitude: number;
  longitude: number;
  technology: string;
  healthState: NetworkHealthState;
  towerId: string | null;
  isSimulated: boolean;
}

export interface NetworkLink {
  id: string;
  key: string;
  name: string;
  sourceNodeId: string;
  targetNodeId: string;
  capacityMbps: number;
  utilizationPercent: number;
  healthState: NetworkHealthState;
  isSimulated: boolean;
}

export interface NetworkTopology {
  nodes: NetworkNode[];
  links: NetworkLink[];
  isSimulated: boolean;
}

export interface RegionalKpi {
  region: string;
  towerCount: number;
  averageLatencyMs: number;
  averagePacketLossPercent: number;
  averageDownloadMbps: number;
  averageUploadMbps: number;
  averageNetworkUtilizationPercent: number;
  averageAvailabilityPercent: number;
  connectedDeviceCount: number;
  healthState: NetworkHealthState;
  isSimulated: boolean;
}

export interface NetworkHealthSummary {
  totalTowers: number;
  operationalTowers: number;
  degradedTowers: number;
  offlineTowers: number;
  unknownTowers: number;
  averageAvailabilityPercent: number;
  averageNetworkUtilizationPercent: number;
  isSimulated: boolean;
}

export interface SimulationStatus {
  enabled: boolean;
  isRunning: boolean;
  isAllowed: boolean;
  lastRunAtUtc: string | null;
  nextRunAtUtc: string | null;
  generatedTelemetryCount: number;
  lastError: string | null;
  intervalSeconds: number;
  retentionDays: number;
  isSimulated: boolean;
}

export interface TelemetryHistoryPage {
  items: TowerTelemetry[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
