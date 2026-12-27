import { useEffect, useRef, useState } from "react";
import {
  MonitorSmartphone,
  RefreshCw,
  Trash2,
  X,
} from "lucide-react";

import {
  getUserSessions,
  revokeAllUserSessions,
  revokeUserSession,
} from "../../services/userService";

import type {
  UserDirectoryItem,
  UserSessionItem,
} from "../../types/userManagement";

interface SessionsDialogProps {
  user: UserDirectoryItem;
  isCurrentUser: boolean;
  onClose: () => void;
  onChanged: (user: UserDirectoryItem) => void;
}

type SessionState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; sessions: UserSessionItem[] };

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function SessionsDialog({
  user,
  isCurrentUser,
  onClose,
  onChanged,
}: SessionsDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [state, setState] = useState<SessionState>({
    status: "loading",
  });

  const [action, setAction] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    const dialog = dialogRef.current;

    if (dialog && !dialog.open) {
      dialog.showModal();
    }

    return () => {
      if (dialog?.open) {
        dialog.close();
      }
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();

    getUserSessions(user.id, controller.signal)
      .then((sessions) => {
        if (!controller.signal.aborted) {
          setState({
            status: "ready",
            sessions,
          });
        }
      })
      .catch((requestError) => {
        if (!controller.signal.aborted) {
          setState({
            status: "error",
            message:
              requestError instanceof Error
                ? requestError.message
                : "Unable to load sessions.",
          });
        }
      });

    return () => controller.abort();
  }, [user.id]);

  async function revokeSession(
    sessionId: string,
  ): Promise<void> {
    if (action) {
      return;
    }

    setAction(sessionId);
    setError("");

    try {
      await revokeUserSession(user.id, sessionId);

      setState((current) =>
        current.status === "ready"
          ? {
              status: "ready",
              sessions: current.sessions.map(
                (session) =>
                  session.id === sessionId
                    ? {
                        ...session,
                        revokedAtUtc:
                          new Date().toISOString(),
                      }
                    : session,
              ),
            }
          : current,
      );

      onChanged(user);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to revoke session.",
      );
    } finally {
      setAction("");
    }
  }

  async function revokeAll(): Promise<void> {
    if (
      action ||
      isCurrentUser ||
      !window.confirm(
        `Revoke every authentication session for ${user.displayName}?`,
      )
    ) {
      return;
    }

    setAction("all");
    setError("");

    try {
      await revokeAllUserSessions(user.id);

      setState((current) =>
        current.status === "ready"
          ? {
              status: "ready",
              sessions: current.sessions.map(
                (session) => ({
                  ...session,
                  revokedAtUtc:
                    session.revokedAtUtc ??
                    new Date().toISOString(),
                }),
              ),
            }
          : current,
      );

      onChanged(user);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to revoke sessions.",
      );
    } finally {
      setAction("");
    }
  }

  return (
    <dialog
      className="user-dialog sessions-dialog"
      ref={dialogRef}
      aria-labelledby="sessions-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!action) {
          onClose();
        }
      }}
    >
      <header className="user-dialog-header">
        <div className="user-dialog-icon">
          <MonitorSmartphone size={24} />
        </div>

        <div>
          <h2 id="sessions-dialog-title">
            Authentication Sessions
          </h2>

          <p>
            Review and revoke sessions for {user.displayName}.
          </p>
        </div>

        <button
          type="button"
          className="icon-button dialog-close"
          disabled={Boolean(action)}
          onClick={onClose}
          aria-label="Close dialog"
        >
          <X size={21} />
        </button>
      </header>

      <div className="user-sessions-toolbar">
        <button
          type="button"
          className="infra-button"
          onClick={() => {
            setState({
              status: "loading",
            });

            getUserSessions(user.id)
              .then((sessions) =>
                setState({
                  status: "ready",
                  sessions,
                }),
              )
              .catch((requestError) =>
                setState({
                  status: "error",
                  message:
                    requestError instanceof Error
                      ? requestError.message
                      : "Unable to load sessions.",
                }),
              );
          }}
          disabled={Boolean(action)}
        >
          <RefreshCw size={16} />
          Refresh
        </button>

        <button
          type="button"
          className="infra-button danger"
          onClick={() => void revokeAll()}
          disabled={
            Boolean(action) || isCurrentUser
          }
          title={
            isCurrentUser
              ? "You cannot revoke all of your own sessions."
              : undefined
          }
        >
          <Trash2 size={16} />
          Revoke all
        </button>
      </div>

      {state.status === "loading" && (
        <div className="user-session-state">
          Loading authentication sessions...
        </div>
      )}

      {state.status === "error" && (
        <div
          className="user-session-state"
          role="alert"
        >
          {state.message}
        </div>
      )}

      {state.status === "ready" && (
        <div className="user-sessions-list">
          {state.sessions.map((session) => {
            const isExpired = session.isExpired;

            const isRevoked =
              session.revokedAtUtc !== null;

            return (
              <article
                key={session.id}
                className="user-session-row"
              >
                <div>
                  <strong>
                    {session.isCurrent
                      ? "Current session"
                      : "Authentication session"}
                  </strong>

                  <span>
                    Created {formatDate(
                      session.createdAtUtc,
                    )}
                  </span>

                  <span>
                    Expires {formatDate(
                      session.expiresAtUtc,
                    )}
                  </span>
                </div>

                <span
                  className={`user-session-status ${
                    isRevoked || isExpired
                      ? "inactive"
                      : "active"
                  }`}
                >
                  {isRevoked
                    ? "Revoked"
                    : isExpired
                      ? "Expired"
                      : "Active"}
                </span>

                <button
                  type="button"
                  className="infra-button danger"
                  disabled={
                    Boolean(action) ||
                    isRevoked ||
                    session.isCurrent
                  }
                  onClick={() =>
                    void revokeSession(session.id)
                  }
                  title={
                    session.isCurrent
                      ? "Your current session cannot be revoked."
                      : undefined
                  }
                >
                  Revoke
                </button>
              </article>
            );
          })}

          {state.sessions.length === 0 && (
            <div className="user-session-state">
              No authentication sessions found.
            </div>
          )}
        </div>
      )}

      {error && (
        <div className="user-form-error" role="alert">
          {error}
        </div>
      )}

      <footer className="user-dialog-footer">
        <button
          type="button"
          className="infra-button"
          onClick={onClose}
          disabled={Boolean(action)}
        >
          Close
        </button>
      </footer>
    </dialog>
  );
}
