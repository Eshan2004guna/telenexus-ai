import { authenticatedFetch } from "./authSession";
import type { OperationsReport, ReportScope } from "../types/reports";

export async function getOperationsReport(scope: ReportScope, signal?: AbortSignal): Promise<OperationsReport> {
  const query = new URLSearchParams({
    fromUtc: scope.fromUtc, toUtc: scope.toUtc, isSimulated: String(scope.isSimulated),
  });
  if (scope.region) query.set("region", scope.region);
  const response = await authenticatedFetch(`/api/reports/operations?${query}`, { signal });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new Error(problem?.message ?? problem?.title ?? `Report request failed (${response.status}).`);
  }
  return response.json() as Promise<OperationsReport>;
}
