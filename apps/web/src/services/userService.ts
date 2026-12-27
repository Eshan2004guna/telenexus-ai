import { authenticatedFetch } from "./authSession";

import type {
  CreateUserRequest,
  ReplaceUserRolesRequest,
  ResetUserPasswordRequest,
  SetUserActiveRequest,
  UpdateUserRequest,
  UserDirectoryPage,
  UserDirectoryItem,
  UserSessionItem,
} from "../types/userManagement";

export interface UserDirectoryFilters {
  search?: string;
  role?: string;
  isActive?: boolean;
}

async function readError(
  response: Response,
  fallback: string,
): Promise<Error> {
  const problem = (await response.json().catch(() => null)) as {
    message?: string;
    detail?: string;
    title?: string;
    errors?: Record<string, string[]>;
  } | null;

  const validationErrors = Object.values(
    problem?.errors ?? {},
  )
    .flat()
    .join(" ");

  return new Error(
    validationErrors ||
      problem?.message ||
      problem?.detail ||
      problem?.title ||
      fallback,
  );
}

export async function getUsers(
  page = 1,
  pageSize = 20,
  signal?: AbortSignal,
  filters: UserDirectoryFilters = {},
): Promise<UserDirectoryPage> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (filters.search?.trim()) {
    params.set("search", filters.search.trim());
  }

  if (filters.role) {
    params.set("role", filters.role);
  }

  if (filters.isActive !== undefined) {
    params.set("isActive", String(filters.isActive));
  }

  const response = await authenticatedFetch(
    `/api/users?${params}`,
    {
      signal,
    },
  );

  if (!response.ok) {
    throw await readError(
      response,
      "Unable to load the user directory.",
    );
  }

  return response.json();
}

export async function getUserRoles(
  signal?: AbortSignal,
): Promise<string[]> {
  const response = await authenticatedFetch("/api/users/roles", {
    signal,
  });

  if (!response.ok) {
    throw await readError(
      response,
      "Unable to load roles.",
    );
  }

  return response.json();
}

async function sendMutation<T>(
  path: string,
  method: "POST" | "PUT" | "PATCH" | "DELETE",
  body?: unknown,
): Promise<T> {
  const response = await authenticatedFetch(path, {
    method,
    headers: body
      ? {
          "Content-Type": "application/json",
        }
      : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    throw await readError(
      response,
      "The user management request failed.",
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json();
}

export function createUser(
  request: CreateUserRequest,
): Promise<UserDirectoryItem> {
  return sendMutation("/api/users", "POST", request);
}

export function updateUser(
  id: string,
  request: UpdateUserRequest,
): Promise<UserDirectoryItem> {
  return sendMutation(
    `/api/users/${encodeURIComponent(id)}/profile`,
    "PUT",
    request,
  );
}

export function replaceUserRoles(
  id: string,
  request: ReplaceUserRolesRequest,
): Promise<UserDirectoryItem> {
  return sendMutation(
    `/api/users/${encodeURIComponent(id)}/roles`,
    "PUT",
    request,
  );
}

export function setUserActive(
  id: string,
  request: SetUserActiveRequest,
): Promise<UserDirectoryItem> {
  return sendMutation(
    `/api/users/${encodeURIComponent(id)}/active`,
    "PATCH",
    request,
  );
}

export function resetUserPassword(
  id: string,
  request: ResetUserPasswordRequest,
): Promise<void> {
  return sendMutation(
    `/api/users/${encodeURIComponent(id)}/password-reset`,
    "POST",
    request,
  );
}

export async function getUserSessions(
  id: string,
  signal?: AbortSignal,
): Promise<UserSessionItem[]> {
  const response = await authenticatedFetch(
    `/api/users/${encodeURIComponent(id)}/sessions`,
    {
      signal,
    },
  );

  if (!response.ok) {
    throw await readError(
      response,
      "Unable to load authentication sessions.",
    );
  }

  return response.json();
}

export function revokeUserSession(
  id: string,
  sessionId: string,
): Promise<void> {
  return sendMutation(
    `/api/users/${encodeURIComponent(id)}/sessions/${encodeURIComponent(sessionId)}`,
    "DELETE",
  );
}

export function revokeAllUserSessions(
  id: string,
): Promise<void> {
  return sendMutation(
    `/api/users/${encodeURIComponent(id)}/sessions`,
    "DELETE",
  );
}
