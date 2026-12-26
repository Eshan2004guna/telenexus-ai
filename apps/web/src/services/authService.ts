import type {
  AuthResponse,
  AuthUser,
  LoginRequest,
  RefreshTokenRequest,
} from "../types/auth";

const AUTH_BASE_URL = "/api/auth";

export class AuthApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);

    this.name = "AuthApiError";
    this.status = status;
  }
}

async function sendRequest(
  path: string,
  options: RequestInit = {},
): Promise<Response> {
  const headers = new Headers(options.headers);

  headers.set("Accept", "application/json");

  if (options.body) {
    headers.set("Content-Type", "application/json");
  }

  const response = await fetch(
    `${AUTH_BASE_URL}${path}`,
    {
      ...options,
      headers,
      cache: "no-store",
      redirect: "error",
    },
  );

  if (!response.ok) {
    let message = "Authentication request failed.";

    switch (response.status) {
      case 400:
        message = "Please check the provided information.";
        break;

      case 401:
        message = "Authentication failed.";
        break;

      case 403:
        message = "You do not have permission.";
        break;

      case 429:
        message = "Too many requests. Please try again later.";
        break;

      default:
        if (response.status >= 500) {
          message = "The authentication service is unavailable.";
        }
        break;
    }

    throw new AuthApiError(response.status, message);
  }

  return response;
}

export const authService = {
  async login(
    request: LoginRequest,
  ): Promise<AuthResponse> {
    const response = await sendRequest("/login", {
      method: "POST",
      body: JSON.stringify(request),
    });

    return (await response.json()) as AuthResponse;
  },

  async refresh(
    refreshToken: string,
  ): Promise<AuthResponse> {
    const request: RefreshTokenRequest = {
      refreshToken,
    };

    const response = await sendRequest("/refresh", {
      method: "POST",
      body: JSON.stringify(request),
    });

    return (await response.json()) as AuthResponse;
  },

  async getCurrentUser(
    accessToken: string,
  ): Promise<AuthUser> {
    const response = await sendRequest("/me", {
      method: "GET",
      headers: {
        Authorization: `Bearer ${accessToken}`,
      },
    });

    return (await response.json()) as AuthUser;
  },

  async logout(accessToken: string): Promise<void> {
    await sendRequest("/logout", {
      method: "POST",
      headers: {
        Authorization: `Bearer ${accessToken}`,
      },
    });
  },
};