import {
  useEffect,
  useState,
} from "react";

import {
  ChevronLeft,
  ChevronRight,
  Plus,
  RefreshCw,
  Search,
  TriangleAlert,
} from "lucide-react";

import { useAuth } from "../auth/AuthContext";

import IncidentFormDialog from "../components/incidents/IncidentFormDialog";
import IncidentDetailsDialog from "../components/incidents/IncidentDetailsDialog";
import WorkOrderFormDialog from "../components/work-orders/WorkOrderFormDialog";

import {
  getAllCellTowers,
} from "../services/cellTowerService";

import {
  getIncident,
  getIncidentDashboard,
  getIncidents,
  getNetworkEngineers,
} from "../services/incidentService";

import type {
  CellTower,
} from "../types/cellTower";

import type {
  AssignableEngineer,
  Incident,
  IncidentDashboardSummary,
  IncidentDetail,
  IncidentPage,
  IncidentSeverity,
  IncidentStatus,
} from "../types/incidentManagement";

import "../styles/incident-management.css";

interface Filters {
  search: string;
  severity: IncidentSeverity | "";
  status: IncidentStatus | "";
  isSimulated: "" | "simulated" | "manual";
}

interface IncidentQuery extends Filters {
  page: number;
  pageSize: number;
}

type PageState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      data: IncidentPage;
      summary: IncidentDashboardSummary;
    };

const emptyFilters: Filters = {
  search: "",
  severity: "",
  status: "",
  isSimulated: "",
};

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function IncidentsPage() {
  const { hasRole } = useAuth();

  const canMutate =
    hasRole(
      "SystemAdministrator",
      "NocOperator",
      "NetworkEngineer",
      "OperationsManager",
    );

  const canManageWorkOrders = hasRole(
    "SystemAdministrator",
    "NocOperator",
    "OperationsManager",
  );

  const [filters, setFilters] =
    useState<Filters>(emptyFilters);

  const [query, setQuery] =
    useState<IncidentQuery>({
      ...emptyFilters,
      page: 1,
      pageSize: 20,
    });

  const [state, setState] =
    useState<PageState>({
      status: "loading",
    });

  const [towers, setTowers] =
    useState<CellTower[]>([]);

  const [engineers, setEngineers] =
    useState<AssignableEngineer[]>([]);

  const [showCreate, setShowCreate] =
    useState(false);

  const [detail, setDetail] =
    useState<IncidentDetail | null>(null);

  const [detailError, setDetailError] =
    useState("");

  const [setupError, setSetupError] =
    useState("");

  const [workOrderIncidentId, setWorkOrderIncidentId] =
    useState<string | null>(null);


  async function loadData(
    nextQuery: IncidentQuery,
    signal?: AbortSignal,
  ): Promise<void> {
    if (signal?.aborted) {
      return;
    }

    try {
      const [page, summary] =
        await Promise.all([
          getIncidents(
            nextQuery.page,
            nextQuery.pageSize,
            signal,
            {
              search:
                nextQuery.search,
              severity:
                nextQuery.severity,
              status:
                nextQuery.status,
              isSimulated:
                nextQuery.isSimulated === ""
                  ? undefined
                  : nextQuery.isSimulated ===
                      "simulated",
            },
          ),
          getIncidentDashboard(
            signal,
          ),
        ]);

      if (!signal?.aborted) {
        setState({
          status: "ready",
          data: page,
          summary,
        });
      }
    } catch (error) {
      if (!signal?.aborted) {
        setState({
          status: "error",
          message:
            error instanceof Error
              ? error.message
              : "Unable to load incidents.",
        });
      }
    }
  }

  useEffect(() => {
    const controller = new AbortController();

    queueMicrotask(() =>
      void loadData(
        query,
        controller.signal,
      ),
    );

    return () => controller.abort();
  }, [query]);

  useEffect(() => {
    const controller = new AbortController();

    queueMicrotask(() => {
      if (controller.signal.aborted) return;
      getAllCellTowers(
        controller.signal,
      )
        .then((data) => {
          if (!controller.signal.aborted) {
            setTowers(data);
          }
        })
        .catch((error) => {
          if (controller.signal.aborted) return;

          setSetupError(
            error instanceof Error
              ? error.message
              : "Unable to load towers.",
          );
        });

      if (!canManageWorkOrders) return;

      getNetworkEngineers(
        controller.signal,
      )
        .then((data) => {
          if (!controller.signal.aborted) {
            setEngineers(data);
          }
        })
        .catch((error) => {
          if (controller.signal.aborted) return;

          setSetupError(
            error instanceof Error
              ? error.message
              : "Unable to load engineers.",
          );
        });
    });

    return () => controller.abort();
  }, [canManageWorkOrders]);

  function load(
    nextQuery: IncidentQuery,
  ) {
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

    load({
      ...emptyFilters,
      page: 1,
      pageSize: query.pageSize,
    });
  }

  async function openIncident(
    incidentId: string,
  ): Promise<void> {
    setDetailError("");

    try {
      const data =
        await getIncident(incidentId);

      setDetail(data);
    } catch (error) {
      setDetailError(
        error instanceof Error
          ? error.message
          : "Unable to load incident.",
      );
    }
  }

  async function reloadDetail() {
    if (!detail) {
      return;
    }

    await openIncident(
      detail.incident.id,
    );

    load(query);
  }

  function handleIncidentSaved(
    incident: Incident,
  ) {
    setShowCreate(false);

    setFilters({
      ...emptyFilters,
      search: incident.title,
    });

    load({
      ...emptyFilters,
      search: incident.title,
      page: 1,
      pageSize: query.pageSize,
    });
  }

  function handleWorkOrderSaved() {
    setWorkOrderIncidentId(null);

    if (detail) {
      void openIncident(
        detail.incident.id,
      );
    }

    load(query);
  }

  const summary =
    state.status === "ready"
      ? state.summary
      : null;

  const page =
    state.status === "ready"
      ? state.data
      : null;

  const incidentOptions =
    detail
      ? [
          detail.incident,
          ...(page?.items.filter(
            (item) =>
              item.id !==
              detail.incident.id,
          ) ?? []),
        ]
      : page?.items ?? [];

  return (
    <section className="incident-page">
      <div className="incident-heading">
        <div className="page-heading">
          <h1>Incidents</h1>

          <p>
            Manage simulated and manual network incidents.
          </p>
        </div>

        <div className="incident-heading-actions">
          <button
            type="button"
            className="infra-button"
            disabled={
              state.status === "loading"
            }
            onClick={() => load(query)}
          >
            <RefreshCw size={16} />
            Refresh
          </button>

          {canMutate && (
            <button
              type="button"
              className="infra-button primary"
              onClick={() =>
                setShowCreate(true)
              }
            >
              <Plus size={18} />
              Create Incident
            </button>
          )}
        </div>
      </div>

      {summary && (
        <div className="incident-summary-grid">
          <article>
            <span>Active incidents</span>
            <strong>
              {
                summary.activeIncidentCount
              }
            </strong>
          </article>

          <article>
            <span>Critical</span>
            <strong>
              {
                summary
                  .criticalIncidentCount
              }
            </strong>
          </article>

          <article>
            <span>High severity</span>
            <strong>
              {
                summary.highIncidentCount
              }
            </strong>
          </article>

          <article>
            <span>Pending work orders</span>
            <strong>
              {
                summary
                  .pendingWorkOrderCount
              }
            </strong>
          </article>

          <article>
            <span>Average MTTR</span>
            <strong>
              {summary.averageMttrMinutes.toFixed(
                2,
              )}
              min
            </strong>
          </article>
        </div>
      )}

      <article className="incident-panel">
        <div className="incident-panel-header">
          <div>
            <h2>Incident Directory</h2>
            <p>
              Simulated telemetry incidents and manual records
            </p>
          </div>

          {page && (
            <span>
              {page.totalCount} incidents
            </span>
          )}
        </div>

        <form
          className="incident-filters"
          onSubmit={(event) => {
            event.preventDefault();

            load({
              ...filters,
              page: 1,
              pageSize: query.pageSize,
            });
          }}
        >
          <div className="incident-field">
            <label htmlFor="incident-search">
              Search
            </label>

            <div className="incident-search">
              <Search size={17} />

              <input
                id="incident-search"
                value={filters.search}
                maxLength={150}
                placeholder="Search title or description..."
                onChange={(event) =>
                  setFilters({
                    ...filters,
                    search:
                      event.target.value,
                  })
                }
              />
            </div>
          </div>

          <div className="incident-field">
            <label htmlFor="incident-severity-filter">
              Severity
            </label>

            <select
              id="incident-severity-filter"
              value={filters.severity}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  severity:
                    event.target
                      .value as
                      | IncidentSeverity
                      | "",
                })
              }
            >
              <option value="">All severities</option>
              <option value="Critical">Critical</option>
              <option value="High">High</option>
              <option value="Medium">Medium</option>
              <option value="Low">Low</option>
            </select>
          </div>

          <div className="incident-field">
            <label htmlFor="incident-status-filter">
              Status
            </label>

            <select
              id="incident-status-filter"
              value={filters.status}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  status:
                    event.target
                      .value as
                      | IncidentStatus
                      | "",
                })
              }
            >
              <option value="">All statuses</option>
              <option value="Open">Open</option>
              <option value="Acknowledged">Acknowledged</option>
              <option value="Investigating">Investigating</option>
              <option value="Resolved">Resolved</option>
              <option value="Closed">Closed</option>
            </select>
          </div>

          <div className="incident-field">
            <label htmlFor="incident-source-filter">
              Source
            </label>

            <select
              id="incident-source-filter"
              value={filters.isSimulated}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  isSimulated:
                    event.target
                      .value as
                      | ""
                      | "simulated"
                      | "manual",
                })
              }
            >
              <option value="">All sources</option>
              <option value="simulated">Simulated</option>
              <option value="manual">Manual</option>
            </select>
          </div>

          <div className="incident-filter-actions">
            <button
              type="submit"
              className="infra-button primary"
            >
              Apply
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
          <div
            className="incident-state"
            role="status"
          >
            Loading incidents...
          </div>
        )}

        {state.status === "error" && (
          <div
            className="incident-state"
            role="alert"
          >
            <h2>Unable to load incidents</h2>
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
            <div className="incident-table-scroll">
              <table className="incident-table">
                <thead>
                  <tr>
                    <th>Incident</th>
                    <th>Tower</th>
                    <th>Severity</th>
                    <th>Status</th>
                    <th>Opened</th>
                    <th>MTTR</th>
                    <th>Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {state.data.items.map(
                    (incident) => (
                      <tr key={incident.id}>
                        <td>
                          <div className="incident-title-cell">
                            <TriangleAlert size={18} />

                            <div>
                              <strong>
                                {incident.title}
                              </strong>

                              <small>
                                {incident.source}
                              </small>
                            </div>
                          </div>
                        </td>

                        <td>
                          {incident.towerName}
                        </td>

                        <td>
                          <span
                            className={`severity-badge ${incident.severity.toLowerCase()}`}
                          >
                            {incident.severity}
                          </span>
                        </td>

                        <td>
                          <span
                            className={`status-badge ${incident.status.toLowerCase()}`}
                          >
                            {incident.status}
                          </span>
                        </td>

                        <td>
                          {formatDate(
                            incident.openedAtUtc,
                          )}
                        </td>

                        <td>
                          {incident.mttrMinutes === null
                            ? "N/A"
                            : `${incident.mttrMinutes.toFixed(
                                2,
                              )} min`}
                        </td>

                        <td>
                          <button
                            type="button"
                            className="infra-button"
                            onClick={() =>
                              void openIncident(
                                incident.id,
                              )
                            }
                          >
                            Details
                          </button>
                        </td>
                      </tr>
                    ),
                  )}

                  {state.data.items.length ===
                    0 && (
                    <tr>
                      <td colSpan={7}>
                        <div className="incident-state">
                          <Search size={24} />
                          <strong>
                            No incidents found
                          </strong>
                          <button
                            type="button"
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

            <div className="incident-pagination">
              <span>
                Page {state.data.page} of{" "}
                {state.data.totalPages}
              </span>

              <div>
                <button
                  type="button"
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

                <button
                  type="button"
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

      {detailError && (
        <div
          className="incident-form-error"
          role="alert"
        >
          {detailError}
        </div>
      )}

      {setupError && (
        <div
          className="incident-form-error"
          role="alert"
        >
          {setupError}
        </div>
      )}

      {showCreate && (
        <IncidentFormDialog
          towers={towers}
          onClose={() =>
            setShowCreate(false)
          }
          onSaved={handleIncidentSaved}
        />
      )}

      {detail && (
        <IncidentDetailsDialog
          detail={detail}
          canMutate={canMutate}
          canCreateWorkOrder={canManageWorkOrders}
          onClose={() =>
            setDetail(null)
          }
          onUpdated={() =>
            void reloadDetail()
          }
          onCreateWorkOrder={(id) =>
            setWorkOrderIncidentId(id)
          }
        />
      )}

      {canManageWorkOrders && workOrderIncidentId && (
        <WorkOrderFormDialog
          incidents={incidentOptions}
          engineers={engineers}
          incidentId={workOrderIncidentId}
          onClose={() =>
            setWorkOrderIncidentId(null)
          }
          onSaved={handleWorkOrderSaved}
        />
      )}
    </section>
  );
}
