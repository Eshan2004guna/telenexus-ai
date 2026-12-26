import { useSyncExternalStore } from "react";

import type { ReactNode } from "react";

import { AuthContext } from "./AuthContext";

import {
  getAuthUser,
  subscribeAuth,
  signIn,
  signOut,
} from "../services/authSession";

import type { UserRole } from "../types/auth";

interface AuthProviderProps {
  children: ReactNode;
}

export default function AuthProvider({
  children,
}: AuthProviderProps) {
  const user = useSyncExternalStore(
    subscribeAuth,
    getAuthUser,
  );

  function hasRole(...roles: UserRole[]): boolean {
    return (
      user?.roles.some((role) => roles.includes(role)) ??
      false
    );
  }

  return (
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated: user !== null,
        login: signIn,
        logout: signOut,
        hasRole,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}