import { authenticatedFetch } from "./authSession";
import type { ForecastReport, ForecastWorkspace } from "../types/predictiveAnalytics";

async function request<T>(path: string, method = "GET", signal?: AbortSignal): Promise<T> {
  const response = await authenticatedFetch(`/api/predictive-analytics${path}`, { method, signal });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new Error(problem?.message ?? problem?.title ?? `Request failed (${response.status}).`);
  }
  return response.json() as Promise<T>;
}
export const getForecastWorkspace = (signal?: AbortSignal) => request<ForecastWorkspace>("", "GET", signal);
export const runForecast = (source: "Telemetry" | "Scenario", signal?: AbortSignal) =>
  request<ForecastReport>(source === "Telemetry" ? "/train" : "/benchmark", "POST", signal);
