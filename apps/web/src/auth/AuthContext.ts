import { createContext, useContext } from "react";

import type {
  AuthUser,
  LoginRequest,
  UserRole,
} from "../types/auth";

export interface AuthContextValue {
  user: AuthUser | null;
  isAuthenticated: boolean;

  login: (request: LoginRequest) => Promise<void>;

  logout: () => Promise<void>;

  hasRole: (...roles: UserRole[]) => boolean;
}

export const AuthContext =
  createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error(
      "useAuth must be used inside AuthProvider.",
    );
  }

  return context;
}