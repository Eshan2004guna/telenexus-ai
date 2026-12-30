export const landingOptions = [
  { path: "/overview", label: "Network Overview" },
  { path: "/topology", label: "Network Topology" },
  { path: "/incidents", label: "Incidents" },
  { path: "/intelligence", label: "AI Intelligence" },
  { path: "/predictive", label: "Predictive Analytics" },
  { path: "/reports", label: "Reports & Analytics" },
] as const;

export type LandingPath = typeof landingOptions[number]["path"];
export interface WorkspacePreferences {
  landingPath: LandingPath;
  sidebarCollapsed: boolean;
  reducedMotion: boolean;
  reportHours: 1 | 6 | 24;
}
export const defaults: WorkspacePreferences = {
  landingPath: "/overview", sidebarCollapsed: false, reducedMotion: false, reportHours: 1,
};

export function normalizePreferences(input: unknown): WorkspacePreferences {
  if (!input || typeof input !== "object") return { ...defaults };
  const p = input as Partial<WorkspacePreferences>;
  return {
    landingPath: landingOptions.some(option => option.path === p.landingPath) ? p.landingPath! : defaults.landingPath,
    sidebarCollapsed: typeof p.sidebarCollapsed === "boolean" ? p.sidebarCollapsed : defaults.sidebarCollapsed,
    reducedMotion: typeof p.reducedMotion === "boolean" ? p.reducedMotion : defaults.reducedMotion,
    reportHours: p.reportHours === 1 || p.reportHours === 6 || p.reportHours === 24 ? p.reportHours : defaults.reportHours,
  };
}

type Snapshot = { preferences: WorkspacePreferences; persistenceAvailable: boolean };
const anonymous: Snapshot = { preferences: defaults, persistenceAvailable: true };
const snapshots = new Map<string, Snapshot>();
const listeners = new Set<() => void>();
const key = (id: string) => `telenexus.workspace.v1.${id}`;

function emit() { listeners.forEach(listener => listener()); }
export function subscribePreferences(listener: () => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

export function readPreferences(id: string | undefined): Snapshot {
  if (!id) return anonymous;
  const existing = snapshots.get(id);
  if (existing) return existing;
  let preferences = { ...defaults };
  let persistenceAvailable = true;
  try {
    const stored = window.localStorage.getItem(key(id));
    if (stored) {
      try { preferences = normalizePreferences(JSON.parse(stored)); }
      catch { /* Corrupt preference data falls back to defaults. */ }
    }
  } catch { persistenceAvailable = false; }
  const snapshot = { preferences, persistenceAvailable };
  snapshots.set(id, snapshot);
  return snapshot;
}

export function updatePreferences(id: string | undefined, patch: Partial<WorkspacePreferences>) {
  if (!id) return;
  const preferences = normalizePreferences({ ...readPreferences(id).preferences, ...patch });
  let persistenceAvailable = true;
  try { window.localStorage.setItem(key(id), JSON.stringify(preferences)); }
  catch { persistenceAvailable = false; }
  snapshots.set(id, { preferences, persistenceAvailable });
  emit();
}

export function resetPreferences(id: string | undefined) {
  if (!id) return;
  let persistenceAvailable = true;
  try { window.localStorage.removeItem(key(id)); }
  catch { persistenceAvailable = false; }
  snapshots.set(id, { preferences: { ...defaults }, persistenceAvailable });
  emit();
}
