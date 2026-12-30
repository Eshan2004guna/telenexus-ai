import { useState } from "react";

import type { FormEvent } from "react";

import {
  Navigate,
  useLocation,
} from "react-router-dom";

import {
  Activity,
  ArrowRight,
  Eye,
  EyeOff,
  LockKeyhole,
  Mail,
  ShieldCheck,
} from "lucide-react";

import { useAuth } from "../auth/AuthContext";
import { useWorkspacePreferences } from "../settings/useWorkspacePreferences";

import { AuthApiError } from "../services/authService";

import {
  navigationGroups,
} from "../components/layout/navigation";

import "../styles/login.css";

export default function LoginPage() {
  const location = useLocation();

  const { login, isAuthenticated } = useAuth();
  const { preferences } = useWorkspacePreferences();

  const [email, setEmail] = useState("");

  const [password, setPassword] = useState("");

  const [showPassword, setShowPassword] =
    useState(false);

  const [loading, setLoading] =
    useState(false);

  const [error, setError] =
    useState("");

  async function handleSubmit(
    event: FormEvent<HTMLFormElement>,
  ) {
    event.preventDefault();

    if (loading) {
      return;
    }

    setError("");
    setLoading(true);

    try {
      await login({
        email: email.trim(),
        password,
      });
    } catch (err: unknown) {
      if (
        err instanceof AuthApiError &&
        err.status === 401
      ) {
        setError(
          "Invalid credentials or account unavailable.",
        );
      } else if (err instanceof AuthApiError) {
        setError(err.message);
      } else {
        setError(
          "Unable to connect to TeleNexus. Please try again.",
        );
      }
    } finally {
      setPassword("");
      setShowPassword(false);
      setLoading(false);
    }
  }

  if (isAuthenticated) {
    const requestedPath = (
      location.state as {
        from?: unknown;
      } | null
    )?.from;

    const isKnownPath = navigationGroups.some(
      (group) =>
        group.items.some(
          (item) =>
            item.path === requestedPath,
        ),
    );

    const destination =
      typeof requestedPath === "string" &&
      isKnownPath
        ? requestedPath
        : preferences.landingPath;

    return (
      <Navigate
        to={destination}
        replace
      />
    );
  }

  return (
    <main className="tn-login">
      <div className="tn-login-content">
        <div className="tn-login-brand">
          <div className="tn-login-logo">
            <Activity size={28} />
          </div>

          <div className="tn-login-brand-name">
            TeleNexus <span>AI</span>
          </div>
        </div>

        <section className="tn-login-card">
          <div className="tn-login-heading">
            <div className="tn-login-shield">
              <ShieldCheck size={28} />
            </div>

            <h1>Welcome back</h1>

            <p>
              Sign in to your network operations
              workspace.
            </p>
          </div>

          <form
            className="tn-login-form"
            onSubmit={handleSubmit}
          >
            {error && (
              <div
                className="tn-login-error"
                role="alert"
              >
                {error}
              </div>
            )}

            <div className="tn-login-field">
              <label htmlFor="login-email">
                Email address
              </label>

              <div className="tn-login-input">
                <Mail size={18} />

                <input
                  id="login-email"
                  type="email"
                  value={email}
                  onChange={(event) =>
                    setEmail(event.target.value)
                  }
                  placeholder="name@company.example"
                  autoComplete="username"
                  disabled={loading}
                  required
                />
              </div>
            </div>

            <div className="tn-login-field">
              <label htmlFor="login-password">
                Password
              </label>

              <div className="tn-login-input">
                <LockKeyhole size={18} />

                <input
                  id="login-password"
                  type={
                    showPassword
                      ? "text"
                      : "password"
                  }
                  value={password}
                  onChange={(event) =>
                    setPassword(event.target.value)
                  }
                  placeholder="Enter your password"
                  autoComplete="current-password"
                  disabled={loading}
                  required
                />

                <button
                  type="button"
                  className="tn-login-toggle"
                  aria-label={
                    showPassword
                      ? "Hide password"
                      : "Show password"
                  }
                  aria-pressed={showPassword}
                  onClick={() =>
                    setShowPassword(!showPassword)
                  }
                  disabled={loading}
                >
                  {showPassword ? (
                    <EyeOff size={18} />
                  ) : (
                    <Eye size={18} />
                  )}
                </button>
              </div>
            </div>

            <button
              type="submit"
              className="tn-login-submit"
              disabled={loading}
            >
              {loading
                ? "Signing in..."
                : "Sign in"}

              {!loading && (
                <ArrowRight size={18} />
              )}
            </button>
          </form>
        </section>

        <div className="tn-login-footer">
          TeleNexus AI · Network Operations Platform
        </div>
      </div>
    </main>
  );
}