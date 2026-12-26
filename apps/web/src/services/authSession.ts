import { authService, AuthApiError } from "./authService";

import type {
  AuthResponse,
  AuthUser,
  LoginRequest,
} from "../types/auth";

let session: AuthResponse | null = null;

let refreshTask: {
  source: AuthResponse;
  promise: Promise<AuthResponse>;
} | null = null;

const listeners = new Set<() => void>();

function setSession(value: AuthResponse | null) {
  session = value;

  listeners.forEach((listener) => listener());
}

export function subscribeAuth(listener: () => void) {
  listeners.add(listener);

  return () => {
    listeners.delete(listener);
  };
}

export function getAuthUser(): AuthUser | null {
  return session?.user ?? null;
}

function requireSession(): AuthResponse {
  if (!session) {
    throw new AuthApiError(401, "Please sign in.");
  }

  return session;
}

export async function signIn(
  request: LoginRequest,
): Promise<void> {
  const result = await authService.login(request);

  setSession(result);
}

async function renewSession(
  previous: AuthResponse,
): Promise<AuthResponse> {
  const current = requireSession();

  if (current.sessionId !== previous.sessionId) {
    throw new AuthApiError(401, "Session changed.");
  }

  if (current.accessToken !== previous.accessToken) {
    return current;
  }

  if (refreshTask?.source === current) {
    return refreshTask.promise;
  }

  const promise: Promise<AuthResponse> = authService
    .refresh(current.refreshToken)
    .then((result) => {
      if (session !== current) {
        throw new AuthApiError(401, "Session changed.");
      }

      setSession(result);

      return result;
    })
    .catch((error: unknown) => {
      if (session === current) {
        setSession(null);
      }

      throw error;
    })
    .finally(() => {
      if (refreshTask?.promise === promise) {
        refreshTask = null;
      }
    });

  refreshTask = {
    source: current,
    promise,
  };

  return promise;
}

async function getFreshSession(): Promise<AuthResponse> {
  const current = requireSession();

  const expiry = Date.parse(current.expiresAtUtc);

  if (
    !Number.isFinite(expiry) ||
    expiry - Date.now() <= 30_000
  ) {
    return renewSession(current);
  }

  return current;
}

export async function signOut(): Promise<void> {
  const original = session;

  if (!original) {
    return;
  }

  try {
    const current = await getFreshSession();

    if (current.sessionId === original.sessionId) {
      await authService.logout(current.accessToken);
    }
  } finally {
    if (session?.sessionId === original.sessionId) {
      setSession(null);
    }
  }
}

export async function authenticatedFetch(
  path: string,
  options: RequestInit = {},
): Promise<Response> {
  const url = new URL(path, window.location.origin);

  if (
    url.origin !== window.location.origin ||
    !url.pathname.startsWith("/api/") ||
    url.pathname.startsWith("/api/auth/")
  ) {
    throw new Error("Invalid protected API endpoint.");
  }

  options.signal?.throwIfAborted();

  const initial = await getFreshSession();

  function send(accessToken: string): Promise<Response> {
    options.signal?.throwIfAborted();

    const headers = new Headers(options.headers);

    headers.set(
      "Authorization",
      `Bearer ${accessToken}`,
    );

    return fetch(path, {
      ...options,
      headers,
      cache: "no-store",
      redirect: "error",
    });
  }

  const response = await send(initial.accessToken);

  if (response.status !== 401) {
    return response;
  }

  options.signal?.throwIfAborted();

  const renewed = await renewSession(initial);

  const retry = await send(renewed.accessToken);

  if (retry.status === 401 && session === renewed) {
    setSession(null);
  }

  return retry;
}