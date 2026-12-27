import { useEffect, useRef, useState } from "react";
import { Power, X } from "lucide-react";

import { setUserActive } from "../../services/userService";

import type {
  UserDirectoryItem,
} from "../../types/userManagement";

interface StatusDialogProps {
  user: UserDirectoryItem;
  onClose: () => void;
  onChanged: (user: UserDirectoryItem) => void;
}

export default function StatusDialog({
  user,
  onClose,
  onChanged,
}: StatusDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  const activating = !user.isActive;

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

  async function changeStatus() {
    if (saving) {
      return;
    }

    setSaving(true);
    setError("");

    try {
      const updated = await setUserActive(user.id, {
        isActive: activating,
      });

      onChanged(updated);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to update account status.",
      );

      setSaving(false);
    }
  }

  return (
    <dialog
      className="user-dialog compact"
      ref={dialogRef}
      aria-labelledby="status-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!saving) {
          onClose();
        }
      }}
    >
      <header className="user-dialog-header">
        <div
          className={`user-dialog-icon ${
            activating ? "" : "danger"
          }`}
        >
          <Power size={24} />
        </div>

        <div>
          <h2 id="status-dialog-title">
            {activating
              ? "Activate Account"
              : "Deactivate Account"}
          </h2>

          <p>
            {user.displayName}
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

      <div className="user-status-body">
        <p>
          {activating
            ? "The user will be able to sign in again."
            : "The user will be prevented from signing in and all active sessions will be revoked."}
        </p>

        {!activating && (
          <div className="user-security-note danger">
            Deactivation is irreversible until an administrator
            explicitly reactivates the account.
          </div>
        )}

        {error && (
          <div className="user-form-error" role="alert">
            {error}
          </div>
        )}
      </div>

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
          type="button"
          className={
            activating
              ? "infra-button primary"
              : "infra-button danger-solid"
          }
          onClick={() => void changeStatus()}
          disabled={saving}
        >
          {saving
            ? "Updating..."
            : activating
              ? "Activate Account"
              : "Deactivate Account"}
        </button>
      </footer>
    </dialog>
  );
}
