export type UserRole =
  | "SystemAdministrator"
  | "NocOperator"
  | "NetworkEngineer"
  | "OperationsManager"
  | "Viewer";

export interface AuthUser {
  id: string;
  email: string;
  displayName: string;
  roles: UserRole[];
  lastLoginAtUtc: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RefreshTokenRequest {
  refreshToken: string;
}

export interface AuthResponse {
  accessToken: string;
  tokenType: string;
  expiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  sessionId: string;
  user: AuthUser;
}

export const ROLE_LABELS: Record<UserRole, string> = {
  SystemAdministrator: "System Administrator",
  NocOperator: "NOC Operator",
  NetworkEngineer: "Network Engineer",
  OperationsManager: "Operations Manager",
  Viewer: "Viewer",
};