import { useSyncExternalStore } from "react";
import { useAuth } from "../auth/AuthContext";
import { readPreferences, resetPreferences, subscribePreferences, updatePreferences } from "./preferencesStore";
import type { WorkspacePreferences } from "./preferencesStore";

export function useWorkspacePreferences() {
  const { user } = useAuth();
  const id = user?.id;
  const snapshot = useSyncExternalStore(subscribePreferences, () => readPreferences(id));
  return {
    ...snapshot,
    update: (patch: Partial<WorkspacePreferences>) => updatePreferences(id, patch),
    reset: () => resetPreferences(id),
  };
}
