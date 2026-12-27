import type { UserRole } from "./auth";

export interface UserDirectoryItem {
  id: string;
  email: string | null;
  displayName: string;
  isActive: boolean;
  emailConfirmed: boolean;
  createdAtUtc: string;
  lastLoginAtUtc: string | null;
  roles: UserRole[];
}

export interface UserDirectoryPage {
  items: UserDirectoryItem[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface CreateUserRequest {
  email: string;
  displayName: string;
  password: string;
  roles: UserRole[];
}

export interface UpdateUserRequest {
  email: string;
  displayName: string;
}

export interface ReplaceUserRolesRequest {
  roles: UserRole[];
}

export interface SetUserActiveRequest {
  isActive: boolean;
}

export interface ResetUserPasswordRequest {
  newPassword: string;
}

export interface UserSessionItem {
  id: string;
  createdAtUtc: string;
  expiresAtUtc: string;
  revokedAtUtc: string | null;
  isExpired: boolean;
  isCurrent: boolean;
}
