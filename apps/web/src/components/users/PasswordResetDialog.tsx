import { useEffect, useRef, useState } from "react";
import { KeyRound, X } from "lucide-react";

import { resetUserPassword } from "../../services/userService";

import type {
  UserDirectoryItem,
} from "../../types/userManagement";

interface PasswordResetDialogProps {
  user: UserDirectoryItem;
  onClose: () => void;
  onReset: (user: UserDirectoryItem) => void;
}

function isValidPassword(password: string): boolean {
  return (
    password.length >= 15 &&
    /[a-z]/.test(password) &&
    /[A-Z]/.test(password) &&
    /\d/.test(password) &&
    /[^A-Za-z0-9]/.test(password)
  );
}

export default function PasswordResetDialog({
  user,
  onClose,
  onReset,
}: PasswordResetDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] =
    useState("");

  const [saving, setSaving] = useState(false);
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

  async function submitForm() {
    if (saving) {
      return;
    }

    setError("");

    if (!isValidPassword(password)) {
      setError(
        "Password must be at least 15 characters and include uppercase, lowercase, number and symbol characters.",
      );
      return;
    }

    if (password !== confirmPassword) {
      setError("Password confirmation does not match.");
      return;
    }

    setSaving(true);

    try {
      await resetUserPassword(user.id, {
        newPassword: password,
      });

      onReset(user);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to reset password.",
      );

      setSaving(false);
    }
  }

  return (
    <dialog
      className="user-dialog"
      ref={dialogRef}
      aria-labelledby="password-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!saving) {
          onClose();
        }
      }}
    >
      <header className="user-dialog-header">
        <div className="user-dialog-icon">
          <KeyRound size={24} />
        </div>

        <div>
          <h2 id="password-dialog-title">
            Reset Password
          </h2>

          <p>
            Set a new secure password for {user.displayName}.
          </p>
        </div>

        <button
          type="button"
          className="icon-button dialog-close"
          disabled={saving}
          onClick={onClose}
          aria-label="Close dialog"
        >
          <X size={21} />
        </button>
      </header>

      <form
        onSubmit={(event) => {
          event.preventDefault();
          void submitForm();
        }}
      >
        <fieldset
          className="user-form-grid"
          disabled={saving}
        >
          <div className="user-form-field full-width">
            <label htmlFor="reset-password">
              New password
            </label>

            <input
              id="reset-password"
              type="password"
              value={password}
              minLength={15}
              maxLength={256}
              required
              autoComplete="new-password"
              onChange={(event) =>
                setPassword(event.target.value)
              }
            />
          </div>

          <div className="user-form-field full-width">
            <label htmlFor="reset-password-confirm">
              Confirm password
            </label>

            <input
              id="reset-password-confirm"
              type="password"
              value={confirmPassword}
              minLength={15}
              maxLength={256}
              required
              autoComplete="new-password"
              onChange={(event) =>
                setConfirmPassword(event.target.value)
              }
            />
          </div>
        </fieldset>

        <div className="user-security-note">
          This action replaces the password and revokes all
          authentication sessions for this account.
        </div>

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
            disabled={saving}
          >
            Cancel
          </button>

          <button
            type="submit"
            className="infra-button primary"
            disabled={saving}
          >
            {saving
              ? "Resetting..."
              : "Reset Password"}
          </button>
        </footer>
      </form>
    </dialog>
  );
}
