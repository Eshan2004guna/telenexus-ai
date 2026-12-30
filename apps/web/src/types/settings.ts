export interface SessionInfo {
  createdAtUtc: string;
  expiresAtUtc: string;
  accessTokenLifetimeMinutes: number;
}
export interface SystemInfo {
  environment: string;
  generatedAtUtc: string;
  databaseConnected: boolean;
  localPasswordLoginEnabled: boolean;
  accessTokenLifetimeMinutes: number;
  simulation: {
    enabled: boolean;
    isRunning: boolean;
    isAllowed: boolean;
    lastRunAtUtc: string | null;
    nextRunAtUtc: string | null;
    generatedTelemetryCount: number;
    hasError: boolean;
    intervalSeconds: number;
    retentionDays: number;
    maxTowersPerRun: number;
    maxTelemetryRowsPerRun: number;
    configuredEnabled: boolean;
  };
  incidentGeneration: {
    configuredEnabled: boolean;
    effectiveEnabled: boolean;
    intervalSeconds: number;
    recoveryHysteresisMinutes: number;
    alertCooldownMinutes: number;
  };
  healthThresholds: {
    degradedLatencyMs: number;
    degradedPacketLossPercent: number;
    degradedNetworkUtilizationPercent: number;
    degradedRsrpDbm: number;
    degradedAvailabilityPercent: number;
    offlineAvailabilityPercent: number;
    offlinePacketLossPercent: number;
  };
  riskThresholds: { metric: string; unit: string; medium: number; high: number; critical: number }[];
}
