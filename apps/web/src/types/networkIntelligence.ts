import type { TowerTelemetry } from "./networkMonitoring";

export type RiskLevel = "Critical" | "High" | "Medium" | "Low" | "Unknown";
export type DataQuality = "Fresh" | "Stale" | "Invalid";

export interface RiskSignal {
  metric: string;
  value: number;
  unit: string;
  threshold: number;
  severity: RiskLevel;
  points: number;
  possibleCause: string;
  recommendation: string;
}

export interface TowerAssessment {
  towerId: string;
  towerCode: string;
  towerName: string;
  region: string;
  technology: string;
  timestampUtc: string;
  isSimulated: boolean;
  healthScore: number | null;
  riskScore: number | null;
  riskLevel: RiskLevel;
  dataQuality: DataQuality;
  signals: RiskSignal[];
}

export interface IntelligenceSnapshot {
  evaluatedAtUtc: string;
  latestTelemetryAtUtc: string;
  reportingTowers: number;
  scoredTowers: number;
  criticalTowers: number;
  highRiskTowers: number;
  staleTowers: number;
  averageHealthScore: number | null;
  towers: TowerAssessment[];
}

export interface BaselineSignal {
  metric: string;
  value: number;
  unit: string;
  median: number;
  medianAbsoluteDeviation: number;
  robustDeviation: number;
  isAnomalous: boolean;
}
export interface TowerIntelligenceDetail {
  assessment: TowerAssessment;
  telemetry: TowerTelemetry;
  baselineSamples: number;
  minimumBaselineSamples: number;
  baselineStatus: "Unavailable" | "Collecting" | "Ready";
  historicalSignals: BaselineSignal[];
  history: TowerTelemetry[];
}
