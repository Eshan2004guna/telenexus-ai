import { useEffect, useState } from "react";
import {
  ChevronLeft,
  ChevronRight,
  KeyRound,
  MonitorSmartphone,
  Pencil,
  Plus,
  Power,
  RefreshCw,
  Search,
  Users,
} from "lucide-react";

import { useAuth } from "../auth/AuthContext";

import {
  getUserRoles,
  getUsers,
} from "../services/userService";

import UserFormDialog from "../components/users/UserFormDialog";
import PasswordResetDialog from "../components/users/PasswordResetDialog";
import StatusDialog from "../components/users/StatusDialog";
import SessionsDialog from "../components/users/SessionsDialog";

import { ROLE_LABELS } from "../types/auth";

import type {
  UserDirectoryItem,
  UserDirectoryPage,
} from "../types/userManagement";

import "../styles/user-management.css";

interface Filters {
  search: string;
  role: string;
  isActive: "" | "active" | "inactive";
}

interface UserQuery extends Filters {
  page: number;
  pageSize: number;
}

type PageState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; data: UserDirectoryPage };

type EditorState =
  | { mode: "create" }
  | { mode: "edit"; user: UserDirectoryItem }
  | null;

type ActionState =
  | { mode: "password"; user: UserDirectoryItem }
  | { mode: "status"; user: UserDirectoryItem }
  | { mode: "sessions"; user: UserDirectoryItem }
  | null;

const emptyFilters: Filters = {
  search: "",
  role: "",
  isActive: "",
};

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function UserManagementPage() {
  const { user: currentUser, logout } = useAuth();

  const currentUserId = currentUser?.id ?? "";

  const [filters, setFilters] =
    useState<Filters>(emptyFilters);

  const [query, setQuery] = useState<UserQuery>({
    ...emptyFilters,
    page: 1,
    pageSize: 20,
  });

  const [state, setState] = useState<PageState>({
    status: "loading",
  });

  const [roles, setRoles] = useState<string[]>([]);
  const [rolesError, setRolesError] = useState("");

  const [editor, setEditor] =
    useState<EditorState>(null);

  const [action, setAction] =
    useState<ActionState>(null);

  const [notice, setNotice] = useState("");

  useEffect(() => {
    const controller = new AbortController();

    getUsers(
      query.page,
      query.pageSize,
      controller.signal,
      {
        search: query.search,
        role: query.role,
        isActive:
          query.isActive === ""
            ? undefined
            : query.isActive === "active",
      },
    )
      .then((data) => {
        if (!controller.signal.aborted) {
          setState({
            status: "ready",
            data,
          });
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setState({
            status: "error",
            message:
              error instanceof Error
                ? error.message
                : "Unable to load the user directory.",
          });
        }
      });

    return () => controller.abort();
  }, [query]);

  useEffect(() => {
    const controller = new AbortController();

    getUserRoles(controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) {
          setRoles(data);
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setRolesError(
            error instanceof Error
              ? error.message
              : "Unable to load roles.",
          );
        }
      });

    return () => controller.abort();
  }, []);

  function load(nextQuery: UserQuery) {
    setState({
      status: "loading",
    });

    setQuery({
      ...nextQuery,
    });
  }

  function resetFilters() {
    setFilters({
      ...emptyFilters,
    });

    setNotice("");

    load({
      ...emptyFilters,
      page: 1,
      pageSize: query.pageSize,
    });
  }

  function handleSaved(
    savedUser: UserDirectoryItem,
    isEditing: boolean,
  ) {
    setEditor(null);

    setNotice(
      isEditing
        ? "User profile and roles updated."
        : "User account created successfully.",
    );

    if (isEditing) {
      load({
        ...query,
      });
      return;
    }

    const nextFilters: Filters = {
      search: savedUser.email ?? "",
      role: "",
      isActive: "",
    };

    setFilters(nextFilters);

    load({
      ...nextFilters,
      page: 1,
      pageSize: query.pageSize,
    });
  }

  function handleStatusChanged(
    updatedUser: UserDirectoryItem,
  ) {
    setAction(null);

    setNotice(
      updatedUser.isActive
        ? "User account activated."
        : "User account deactivated and sessions revoked.",
    );

    load({
      ...query,
    });
  }

  function handlePasswordReset(
    resetUser: UserDirectoryItem,
  ) {
    setAction(null);

    setNotice(
      resetUser.id === currentUserId
        ? "Password reset. Please sign in again."
        : "Password reset and authentication sessions revoked.",
    );

    if (resetUser.id === currentUserId) {
      void logout();
    }
  }

  function handleSessionsChanged() {
    setAction(null);
    setNotice("Authentication sessions updated.");
  }

  return (
    <section className="user-management-page">
      <div className="user-heading">
        <div className="page-heading">
          <h1>User Management</h1>

          <p>
            Manage accounts, role assignments, account status
            and authentication sessions.
          </p>
        </div>

        <div className="user-heading-actions">
          <button
            className="infra-button"
            onClick={() => load(query)}
            disabled={state.status === "loading"}
          >
            <RefreshCw size={16} />
            Refresh
          </button>

          <button
            className="infra-button primary"
            onClick={() => {
              setNotice("");
              setEditor({
                mode: "create",
              });
            }}
          >
            <Plus size={18} />
            Create User
          </button>
        </div>
      </div>

      {notice && (
        <div
          className="user-success-notice"
          role="status"
        >
          {notice}
        </div>
      )}

      {rolesError && (
        <div
          className="user-role-error"
          role="alert"
        >
          {rolesError}
        </div>
      )}

      <article className="user-panel">
        <div className="user-panel-header">
          <div className="user-panel-title">
            <Users size={20} />
            <h2>User Directory</h2>
          </div>

          {state.status === "ready" && (
            <span className="user-count">
              {state.data.totalCount} users
            </span>
          )}
        </div>

        <form
          className="user-filters"
          onSubmit={(event) => {
            event.preventDefault();
            setNotice("");

            load({
              ...filters,
              page: 1,
              pageSize: query.pageSize,
            });
          }}
        >
          <div className="user-field">
            <label htmlFor="user-search">
              Search
            </label>

            <div className="user-search">
              <Search size={17} />

              <input
                id="user-search"
                placeholder="Search name or email..."
                value={filters.search}
                maxLength={150}
                onChange={(event) =>
                  setFilters({
                    ...filters,
                    search: event.target.value,
                  })
                }
              />
            </div>
          </div>

          <div className="user-field">
            <label htmlFor="user-role-filter">
              Role
            </label>

            <select
              id="user-role-filter"
              value={filters.role}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  role: event.target.value,
                })
              }
            >
              <option value="">All roles</option>

              {roles.map((role) => (
                <option key={role} value={role}>
                  {ROLE_LABELS[
                    role as keyof typeof ROLE_LABELS
                  ] ?? role}
                </option>
              ))}
            </select>
          </div>

          <div className="user-field">
            <label htmlFor="user-status-filter">
              Account status
            </label>

            <select
              id="user-status-filter"
              value={filters.isActive}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  isActive: event.target.value as
                    | ""
                    | "active"
                    | "inactive",
                })
              }
            >
              <option value="">All statuses</option>
              <option value="active">Active</option>
              <option value="inactive">Inactive</option>
            </select>
          </div>

          <div className="user-filter-actions">
            <button
              type="submit"
              className="infra-button primary"
            >
              Apply filters
            </button>

            <button
              type="button"
              className="infra-button"
              onClick={resetFilters}
            >
              Reset
            </button>
          </div>
        </form>

        {state.status === "loading" && (
          <div className="user-state" role="status">
            Loading user directory...
          </div>
        )}

        {state.status === "error" && (
          <div className="user-state" role="alert">
            <h2>Unable to load user directory</h2>
            <p>{state.message}</p>

            <button
              className="infra-button"
              onClick={() => load(query)}
            >
              Try again
            </button>
          </div>
        )}

        {state.status === "ready" && (
          <>
            <div className="user-table-scroll">
              <table className="user-table">
                <thead>
                  <tr>
                    <th>User</th>
                    <th>Roles</th>
                    <th>Status</th>
                    <th>Last login</th>
                    <th>Created</th>
                    <th>Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {state.data.items.map((directoryUser) => {
                    const isCurrent =
                      directoryUser.id === currentUserId;

                    return (
                      <tr key={directoryUser.id}>
                        <td>
                          <div className="user-identity">
                            <div className="user-avatar">
                              {directoryUser.displayName
                                .slice(0, 1)
                                .toUpperCase()}
                            </div>

                            <div>
                              <strong>
                                {directoryUser.displayName}
                              </strong>

                              <small>
                                {directoryUser.email ??
                                  "No email"}
                              </small>
                            </div>
                          </div>
                        </td>

                        <td>
                          <div className="user-role-badges">
                            {directoryUser.roles.map(
                              (role) => (
                                <span
                                  key={role}
                                  className="user-role-badge"
                                >
                                  {ROLE_LABELS[role] ??
                                    role}
                                </span>
                              ),
                            )}
                          </div>
                        </td>

                        <td>
                          <span
                            className={`user-account-status ${
                              directoryUser.isActive
                                ? "active"
                                : "inactive"
                            }`}
                          >
                            <span />
                            {directoryUser.isActive
                              ? "Active"
                              : "Inactive"}
                          </span>
                        </td>

                        <td>
                          {directoryUser.lastLoginAtUtc
                            ? formatDate(
                                directoryUser.lastLoginAtUtc,
                              )
                            : "Never"}
                        </td>

                        <td>
                          {formatDate(
                            directoryUser.createdAtUtc,
                          )}
                        </td>

                        <td>
                          <div className="user-row-actions">
                            <button
                              className="infra-button"
                              title="Edit user"
                              aria-label={`Edit ${directoryUser.displayName}`}
                              onClick={() => {
                                setNotice("");
                                setEditor({
                                  mode: "edit",
                                  user: directoryUser,
                                });
                              }}
                            >
                              <Pencil size={16} />
                            </button>

                            <button
                              className="infra-button"
                              title="Reset password"
                              aria-label={`Reset password for ${directoryUser.displayName}`}
                              onClick={() => {
                                setNotice("");
                                setAction({
                                  mode: "password",
                                  user: directoryUser,
                                });
                              }}
                            >
                              <KeyRound size={16} />
                            </button>

                            <button
                              className="infra-button"
                              title="Authentication sessions"
                              aria-label={`Manage sessions for ${directoryUser.displayName}`}
                              onClick={() => {
                                setNotice("");
                                setAction({
                                  mode: "sessions",
                                  user: directoryUser,
                                });
                              }}
                            >
                              <MonitorSmartphone size={16} />
                            </button>

                            <button
                              className={`infra-button ${
                                directoryUser.isActive
                                  ? "danger"
                                  : ""
                              }`}
                              title={
                                isCurrent
                                  ? "You cannot deactivate your own account."
                                  : directoryUser.isActive
                                    ? "Deactivate account"
                                    : "Activate account"
                              }
                              aria-label={
                                directoryUser.isActive
                                  ? `Deactivate ${directoryUser.displayName}`
                                  : `Activate ${directoryUser.displayName}`
                              }
                              disabled={
                                isCurrent &&
                                directoryUser.isActive
                              }
                              onClick={() => {
                                setNotice("");
                                setAction({
                                  mode: "status",
                                  user: directoryUser,
                                });
                              }}
                            >
                              <Power size={16} />
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}

                  {state.data.items.length === 0 && (
                    <tr>
                      <td colSpan={6}>
                        <div className="user-state">
                          <Search size={24} />
                          <strong>No users found</strong>
                          <p>
                            Try changing the search or filters.
                          </p>

                          <button
                            className="infra-button"
                            onClick={resetFilters}
                          >
                            Clear filters
                          </button>
                        </div>
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>

            <div className="user-pagination">
              <span>
                Showing{" "}
                {state.data.items.length === 0
                  ? 0
                  : (state.data.page - 1) *
                      state.data.pageSize +
                    1}
                {"–"}
                {state.data.items.length === 0
                  ? 0
                  : (state.data.page - 1) *
                      state.data.pageSize +
                    state.data.items.length}{" "}
                of {state.data.totalCount} users
              </span>

              <div className="pagination-actions">
                <select
                  aria-label="Rows per page"
                  value={query.pageSize}
                  onChange={(event) =>
                    load({
                      ...query,
                      page: 1,
                      pageSize: Number(
                        event.target.value,
                      ),
                    })
                  }
                >
                  <option value={5}>5 rows</option>
                  <option value={10}>10 rows</option>
                  <option value={20}>20 rows</option>
                  <option value={50}>50 rows</option>
                </select>

                <button
                  className="infra-button"
                  disabled={query.page <= 1}
                  onClick={() =>
                    load({
                      ...query,
                      page: query.page - 1,
                    })
                  }
                  aria-label="Previous page"
                >
                  <ChevronLeft size={18} />
                </button>

                <span>
                  {state.data.totalPages === 0
                    ? 0
                    : state.data.page}{" "}
                  / {state.data.totalPages}
                </span>

                <button
                  className="infra-button"
                  disabled={
                    query.page >=
                    state.data.totalPages
                  }
                  onClick={() =>
                    load({
                      ...query,
                      page: query.page + 1,
                    })
                  }
                  aria-label="Next page"
                >
                  <ChevronRight size={18} />
                </button>
              </div>
            </div>
          </>
        )}
      </article>

      {editor && (
        <UserFormDialog
          key={
            editor.mode === "edit"
              ? editor.user.id
              : "create"
          }
          user={
            editor.mode === "edit"
              ? editor.user
              : null
          }
          roles={roles}
          currentUserId={currentUserId}
          onClose={() => setEditor(null)}
          onSaved={handleSaved}
        />
      )}

      {action?.mode === "password" && (
        <PasswordResetDialog
          key={`password-${action.user.id}`}
          user={action.user}
          onClose={() => setAction(null)}
          onReset={handlePasswordReset}
        />
      )}

      {action?.mode === "status" && (
        <StatusDialog
          key={`status-${action.user.id}`}
          user={action.user}
          onClose={() => setAction(null)}
          onChanged={handleStatusChanged}
        />
      )}

      {action?.mode === "sessions" && (
        <SessionsDialog
          key={`sessions-${action.user.id}`}
          user={action.user}
          isCurrentUser={
            action.user.id === currentUserId
          }
          onClose={() => setAction(null)}
          onChanged={handleSessionsChanged}
        />
      )}
    </section>
  );
}
