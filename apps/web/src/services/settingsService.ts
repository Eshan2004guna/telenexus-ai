import { authenticatedFetch } from "./authSession";
import type { SessionInfo, SystemInfo } from "../types/settings";

async function get<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await authenticatedFetch(path, { signal });
  if (!response.ok) throw new Error(`Unable to load settings (${response.status}).`);
  return response.json() as Promise<T>;
}
export const getSessionInfo = (signal?: AbortSignal) => get<SessionInfo>("/api/settings/session", signal);
export const getSystemInfo = (signal?: AbortSignal) => get<SystemInfo>("/api/settings/system", signal);
