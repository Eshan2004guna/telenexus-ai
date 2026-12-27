import { authenticatedFetch } from "./authSession";

import type {
  CurrentNetworkMetrics,
  NetworkHealthSummary,
  NetworkTopology,
  RegionalKpi,
  SimulationStatus,
  TelemetryHistoryPage,
} from "../types/networkMonitoring";

async function readError(
  response: Response,
  fallback: string,
): Promise<Error> {
  const problem = (await response.json().catch(() => null)) as {
    message?: string;
    detail?: string;
    title?: string;
  } | null;

  return new Error(
    problem?.message ||
      problem?.detail ||
      problem?.title ||
      fallback,
  );
}

async function getJson<T>(
  path: string,
  signal?: AbortSignal,
): Promise<T> {
  const response = await authenticatedFetch(path, {
    signal,
  });

  if (!response.ok) {
    throw await readError(
      response,
      "Unable to load network monitoring data.",
    );
  }

  return response.json();
}

export function getCurrentNetworkMetrics(
  signal?: AbortSignal,
): Promise<CurrentNetworkMetrics> {
  return getJson(
    "/api/network-monitoring/current",
    signal,
  );
}

export function getNetworkTopology(
  signal?: AbortSignal,
): Promise<NetworkTopology> {
  return getJson(
    "/api/network-monitoring/topology",
    signal,
  );
}

export function getRegionalKpis(
  signal?: AbortSignal,
): Promise<RegionalKpi[]> {
  return getJson(
    "/api/network-monitoring/regions",
    signal,
  );
}

export function getNetworkHealth(
  signal?: AbortSignal,
): Promise<NetworkHealthSummary> {
  return getJson(
    "/api/network-monitoring/health",
    signal,
  );
}

export function getSimulationStatus(
  signal?: AbortSignal,
): Promise<SimulationStatus> {
  return getJson(
    "/api/network-monitoring/simulation",
    signal,
  );
}

export function getTowerTelemetryHistory(
  towerId: string,
  page = 1,
  pageSize = 100,
  fromUtc?: string,
  toUtc?: string,
  signal?: AbortSignal,
): Promise<TelemetryHistoryPage> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (fromUtc) {
    params.set("fromUtc", fromUtc);
  }

  if (toUtc) {
    params.set("toUtc", toUtc);
  }

  return getJson(
    `/api/network-monitoring/towers/${encodeURIComponent(towerId)}/history?${params}`,
    signal,
  );
}

async function controlSimulation(
  action: "start" | "stop" | "run",
): Promise<unknown> {
  const response = await authenticatedFetch(
    `/api/network-monitoring/simulation/${action}`,
    {
      method: "POST",
    },
  );

  if (!response.ok) {
    throw await readError(
      response,
      "Unable to update the network simulation.",
    );
  }

  return response.json();
}

export function startSimulation(): Promise<unknown> {
  return controlSimulation("start");
}

export function stopSimulation(): Promise<unknown> {
  return controlSimulation("stop");
}

export function runSimulation(): Promise<unknown> {
  return controlSimulation("run");
}
