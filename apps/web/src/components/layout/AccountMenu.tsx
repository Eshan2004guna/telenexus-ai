import { useEffect, useId, useRef, useState } from "react";

import {
  ChevronDown,
  LogOut,
  ShieldCheck,
} from "lucide-react";

import { useAuth } from "../../auth/AuthContext";

import { ROLE_LABELS } from "../../types/auth";

import "../../styles/account-menu.css";

export default function AccountMenu() {
  const { user, logout } = useAuth();

  const [open, setOpen] = useState(false);

  const [signingOut, setSigningOut] = useState(false);

  const containerRef = useRef<HTMLDivElement>(null);

  const triggerRef = useRef<HTMLButtonElement>(null);

  const panelId = useId();

  useEffect(() => {
    if (!open) {
      return;
    }

    function handlePointerDown(event: PointerEvent) {
      if (
        event.target instanceof Node &&
        !containerRef.current?.contains(event.target)
      ) {
        setOpen(false);
      }
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setOpen(false);

        triggerRef.current?.focus();
      }
    }

    document.addEventListener(
      "pointerdown",
      handlePointerDown,
    );

    document.addEventListener(
      "keydown",
      handleKeyDown,
    );

    return () => {
      document.removeEventListener(
        "pointerdown",
        handlePointerDown,
      );

      document.removeEventListener(
        "keydown",
        handleKeyDown,
      );
    };
  }, [open]);

  async function handleLogout() {
    if (signingOut) {
      return;
    }

    setSigningOut(true);

    try {
      await logout();
    } catch {
      window.alert(
        "Signed out locally, but server session revocation could not be confirmed.",
      );
    } finally {
      setSigningOut(false);
    }
  }

  if (!user) {
    return null;
  }

  const displayName =
    user.displayName.trim() || user.email;

  const initials = displayName
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0].toUpperCase())
    .join("");

  const roleLabel = user.roles
    .map((role) => ROLE_LABELS[role] ?? role)
    .join(", ");

  return (
    <div
      className="tn-account"
      ref={containerRef}
    >
      <button
        ref={triggerRef}
        type="button"
        className="tn-account-trigger"
        aria-label={`Account options for ${displayName}`}
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((value) => !value)}
      >
        <div className="tn-account-avatar">
          {initials}
        </div>

        <div className="tn-account-identity">
          <strong>{displayName}</strong>

          <small>{roleLabel}</small>
        </div>

        <ChevronDown
          size={15}
          className={
            open
              ? "tn-account-chevron expanded"
              : "tn-account-chevron"
          }
        />
      </button>

      {open && (
        <div
          id={panelId}
          className="tn-account-panel"
          aria-label="Account details"
        >
          <div className="tn-account-panel-header">
            <div className="tn-account-avatar large">
              {initials}
            </div>

            <strong>{displayName}</strong>

            <span>{user.email}</span>
          </div>

          <div className="tn-account-role-section">
            <div className="tn-account-role-title">
              <ShieldCheck size={16} />

              Account roles
            </div>

            {user.roles.map((role) => (
              <span
                key={role}
                className="tn-account-role-badge"
              >
                {ROLE_LABELS[role] ?? role}
              </span>
            ))}
          </div>

          <div className="tn-account-panel-footer">
            <button
              type="button"
              className="tn-account-logout"
              disabled={signingOut}
              onClick={() => void handleLogout()}
            >
              <LogOut size={17} />

              {signingOut
                ? "Signing out..."
                : "Sign out"}
            </button>
          </div>
        </div>
      )}
    </div>
  );
}