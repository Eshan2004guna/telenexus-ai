import { authenticatedFetch } from "./authSession";
import type {
  IntelligenceSnapshot,
  TowerIntelligenceDetail,
} from "../types/networkIntelligence";

async function read<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await authenticatedFetch(path, { signal });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new Error(problem?.message ?? problem?.title ?? `Intelligence request failed (${response.status}).`);
  }
  return response.json() as Promise<T>;
}
export function getIntelligence(signal?: AbortSignal) {
  return read<IntelligenceSnapshot>("/api/network-intelligence/current", signal);
}
export function getTowerIntelligence(id: string, signal?: AbortSignal) {
  return read<TowerIntelligenceDetail>(
    `/api/network-intelligence/towers/${encodeURIComponent(id)}`, signal,
  );
}
