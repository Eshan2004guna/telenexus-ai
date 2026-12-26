import { useAuth } from "./AuthContext";

export function useTowerPermissions() {
  const { hasRole } = useAuth();

  const canWrite = hasRole(
    "SystemAdministrator",
    "NetworkEngineer",
  );

  const canDelete = hasRole(
    "SystemAdministrator",
  );

  return {
    canWrite,
    canDelete,
  };
}