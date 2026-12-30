export interface ReportScope {
  fromUtc: string;
  toUtc: string;
  region: string | null;
  isSimulated: boolean;
}
export interface ReportKpis {
  samples: number;
  validSamples: number;
  reportingTowers: number;
  averageAvailability: number | null;
  averageLatency: number | null;
  averagePacketLoss: number | null;
  averageUtilization: number | null;
  averageDownload: number | null;
}
export interface CountReport { label: string; count: number }
export interface OperationsReport {
  generatedAtUtc: string;
  scope: ReportScope;
  availableRegions: string[];
  registeredTowers: number;
  network: ReportKpis;
  regions: { region: string; kpis: ReportKpis }[];
  trend: { fromUtc: string; toUtc: string; kpis: ReportKpis }[];
  incidents: {
    opened: number; currentlyActive: number; resolvedWithinWindow: number;
    averageResolutionMinutes: number | null; severity: CountReport[]; status: CountReport[];
  };
  workOrders: {
    created: number; currentlyPending: number; currentlyOverdue: number;
    completedWithinWindow: number; averageCompletionMinutes: number | null; status: CountReport[];
  };
  risk: {
    assessedTowers: number; unscoredTowers: number; levels: CountReport[];
    highestRisk: { towerCode: string; towerName: string; region: string; observedAtUtc: string; riskLevel: string; riskScore: number | null }[];
  };
}
