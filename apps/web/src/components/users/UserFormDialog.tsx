import { useEffect, useRef, useState } from "react";
import { ShieldCheck, X } from "lucide-react";

import {
  createUser,
  replaceUserRoles,
  updateUser,
} from "../../services/userService";

import { ROLE_LABELS } from "../../types/auth";

import type { UserRole } from "../../types/auth";
import type {
  UserDirectoryItem,
} from "../../types/userManagement";

interface UserFormDialogProps {
  user: UserDirectoryItem | null;
  roles: readonly string[];
  currentUserId: string;
  onClose: () => void;
  onSaved: (
    user: UserDirectoryItem,
    isEditing: boolean,
  ) => void;
}

interface FormValues {
  email: string;
  displayName: string;
  password: string;
  confirmPassword: string;
  roles: UserRole[];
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

export default function UserFormDialog({
  user,
  roles,
  currentUserId,
  onClose,
  onSaved,
}: UserFormDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [values, setValues] = useState<FormValues>({
    email: user?.email ?? "",
    displayName: user?.displayName ?? "",
    password: "",
    confirmPassword: "",
    roles: user?.roles ?? [],
  });

  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  const isEditing = user !== null;

  const protectOwnAdministrator =
    user !== null &&
    user.id === currentUserId &&
    user.roles.includes("SystemAdministrator");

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

  function updateField<K extends keyof FormValues>(
    field: K,
    value: FormValues[K],
  ) {
    setValues((current) => ({
      ...current,
      [field]: value,
    }));
  }

  function toggleRole(role: UserRole) {
    if (
      protectOwnAdministrator &&
      role === "SystemAdministrator"
    ) {
      return;
    }

    updateField(
      "roles",
      values.roles.includes(role)
        ? values.roles.filter((item) =>
            item !== role)
        : [...values.roles, role],
    );
  }

  async function submitForm() {
    if (saving) {
      return;
    }

    setError("");

    const email = values.email.trim();
    const displayName = values.displayName.trim();

    if (
      !email ||
      !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)
    ) {
      setError("Enter a valid email address.");
      return;
    }

    if (!displayName) {
      setError("Display name is required.");
      return;
    }

    if (values.roles.length === 0) {
      setError("Assign at least one role.");
      return;
    }

    if (!isEditing && !isValidPassword(values.password)) {
      setError(
        "Password must be at least 15 characters and include uppercase, lowercase, number and symbol characters.",
      );
      return;
    }

    if (
      !isEditing &&
      values.password !== values.confirmPassword
    ) {
      setError("Password confirmation does not match.");
      return;
    }

    setSaving(true);

    try {
      let savedUser: UserDirectoryItem;

      if (isEditing && user) {
        savedUser = await updateUser(user.id, {
          email,
          displayName,
        });

        const currentRoles = [...user.roles].sort();
        const selectedRoles = [...values.roles].sort();

        if (
          currentRoles.join("|") !==
          selectedRoles.join("|")
        ) {
          savedUser = await replaceUserRoles(user.id, {
            roles: values.roles,
          });
        }
      } else {
        savedUser = await createUser({
          email,
          displayName,
          password: values.password,
          roles: values.roles,
        });
      }

      onSaved(savedUser, isEditing);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to save the user.",
      );

      setSaving(false);
    }
  }

  return (
    <dialog
      className="user-dialog"
      ref={dialogRef}
      aria-labelledby="user-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!saving) {
          onClose();
        }
      }}
    >
      <header className="user-dialog-header">
        <div className="user-dialog-icon">
          <ShieldCheck size={24} />
        </div>

        <div>
          <h2 id="user-dialog-title">
            {isEditing ? "Edit User" : "Create User"}
          </h2>

          <p>
            {isEditing
              ? "Update profile information and role assignments."
              : "Create an account with secure credentials."}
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
          <div className="user-form-field">
            <label htmlFor="user-email">
              Email address
            </label>

            <input
              id="user-email"
              type="email"
              value={values.email}
              maxLength={256}
              required
              autoComplete="email"
              onChange={(event) =>
                updateField(
                  "email",
                  event.target.value,
                )
              }
            />
          </div>

          <div className="user-form-field">
            <label htmlFor="user-display-name">
              Display name
            </label>

            <input
              id="user-display-name"
              value={values.displayName}
              maxLength={150}
              required
              autoComplete="name"
              onChange={(event) =>
                updateField(
                  "displayName",
                  event.target.value,
                )
              }
            />
          </div>

          {!isEditing && (
            <>
              <div className="user-form-field">
                <label htmlFor="user-password">
                  Temporary password
                </label>

                <input
                  id="user-password"
                  type="password"
                  value={values.password}
                  minLength={15}
                  maxLength={256}
                  required
                  autoComplete="new-password"
                  onChange={(event) =>
                    updateField(
                      "password",
                      event.target.value,
                    )
                  }
                />
              </div>

              <div className="user-form-field">
                <label htmlFor="user-password-confirm">
                  Confirm password
                </label>

                <input
                  id="user-password-confirm"
                  type="password"
                  value={values.confirmPassword}
                  minLength={15}
                  maxLength={256}
                  required
                  autoComplete="new-password"
                  onChange={(event) =>
                    updateField(
                      "confirmPassword",
                      event.target.value,
                    )
                  }
                />
              </div>
            </>
          )}

          <div className="user-form-field full-width">
            <span className="user-form-label">
              Role assignments
            </span>

            <div className="user-role-options">
              {roles.map((role) => {
                const typedRole = role as UserRole;

                return (
                  <label
                    key={role}
                    className="user-role-option"
                  >
                    <input
                      type="checkbox"
                      checked={
                        values.roles.includes(typedRole)
                      }
                      disabled={
                        protectOwnAdministrator &&
                        typedRole ===
                          "SystemAdministrator"
                      }
                      onChange={() =>
                        toggleRole(typedRole)
                      }
                    />

                    <span>
                      {ROLE_LABELS[typedRole] ?? role}
                    </span>
                  </label>
                );
              })}
            </div>

            {protectOwnAdministrator && (
              <small className="user-form-hint">
                Your administrator role cannot be removed.
              </small>
            )}
          </div>
        </fieldset>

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
              ? "Saving..."
              : isEditing
                ? "Save Changes"
                : "Create User"}
          </button>
        </footer>
      </form>
    </dialog>
  );
}
