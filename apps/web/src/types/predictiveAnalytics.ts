export interface ForecastMetrics {
  truePositive: number;
  trueNegative: number;
  falsePositive: number;
  falseNegative: number;
  accuracy: number;
  precision: number | null;
  recall: number;
  f1: number;
}
export interface ForecastDriver { feature: string; contribution: number }
export interface TowerForecast {
  towerId: string; towerCode: string; towerName: string; region: string;
  observedAtUtc: string; forecastAtUtc: string; currentlyHighRisk: boolean;
  score: number; forecastClass: "Elevated" | "Lower"; drivers: ForecastDriver[];
}
export interface ForecastReport {
  source: "Telemetry" | "Scenario"; status: "Ready" | "Collecting"; message: string;
  completedAtUtc: string; horizonMinutes: number; sites: number; sampleCount: number;
  trainingRows: number; trainingPositive: number; testRows: number; testPositive: number;
  purgedRows: number; splitUtc: string | null; modelMetrics: ForecastMetrics | null;
  persistenceMetrics: ForecastMetrics | null; forecasts: TowerForecast[];
}
export interface ForecastWorkspace {
  telemetry: ForecastReport | null; scenario: ForecastReport | null; isTraining: boolean;
}
