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
} from "lucide-react";

import { useAuth } from "../auth/AuthContext";

import WorkOrderFormDialog from "../components/work-orders/WorkOrderFormDialog";
import WorkOrderDetailsDialog from "../components/work-orders/WorkOrderDetailsDialog";

import {
  getIncidents,
  getNetworkEngineers,
  getWorkOrder,
  getWorkOrderDashboard,
  getWorkOrders,
} from "../services/incidentService";

import type {
  AssignableEngineer,
  Incident,
  WorkOrder,
  WorkOrderDashboardSummary,
  WorkOrderDetail,
  WorkOrderPage,
  WorkOrderPriority,
  WorkOrderStatus,
} from "../types/incidentManagement";

import "../styles/incident-management.css";

interface Filters {
  search: string;
  status: WorkOrderStatus | "";
  priority: WorkOrderPriority | "";
}

interface WorkOrderQuery extends Filters {
  page: number;
  pageSize: number;
}

type PageState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      data: WorkOrderPage;
      summary: WorkOrderDashboardSummary;
    };

const emptyFilters: Filters = {
  search: "",
  status: "",
  priority: "",
};

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function WorkOrdersPage() {
  const {
    user,
    hasRole,
  } = useAuth();

  const canManage =
    hasRole(
      "SystemAdministrator",
      "NocOperator",
      "OperationsManager",
    );

  const canUpdate =
    hasRole(
      "SystemAdministrator",
      "NocOperator",
      "NetworkEngineer",
      "OperationsManager",
    );

  const currentUserId = user?.id ?? "";

  const [filters, setFilters] =
    useState<Filters>(emptyFilters);

  const [query, setQuery] =
    useState<WorkOrderQuery>({
      ...emptyFilters,
      page: 1,
      pageSize: 20,
    });

  const [state, setState] =
    useState<PageState>({
      status: "loading",
    });

  const [incidents, setIncidents] =
    useState<Incident[]>([]);

  const [engineers, setEngineers] =
    useState<AssignableEngineer[]>([]);

  const [showCreate, setShowCreate] =
    useState(false);

  const [detail, setDetail] =
    useState<WorkOrderDetail | null>(null);

  const [detailError, setDetailError] =
    useState("");

  const [setupError, setSetupError] =
    useState("");


  async function loadData(
    nextQuery: WorkOrderQuery,
    signal?: AbortSignal,
  ): Promise<void> {
    if (signal?.aborted) {
      return;
    }

    try {
      const [page, summary] =
        await Promise.all([
          getWorkOrders(
            nextQuery.page,
            nextQuery.pageSize,
            signal,
            {
              search:
                nextQuery.search,
              status:
                nextQuery.status,
              priority:
                nextQuery.priority,
            },
          ),
          getWorkOrderDashboard(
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
              : "Unable to load work orders.",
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
    if (!canManage) return;

    const controller = new AbortController();

    queueMicrotask(() => {
      if (controller.signal.aborted) return;
      getIncidents(
        1,
        100,
        controller.signal,
      )
        .then((page) => {
          if (!controller.signal.aborted) {
            setIncidents(page.items);
          }
        })
        .catch((error) => {
          if (controller.signal.aborted) return;

          setSetupError(
            error instanceof Error
              ? error.message
              : "Unable to load incidents.",
          );
        });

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
  }, [canManage]);

  function load(
    nextQuery: WorkOrderQuery,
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

  async function openWorkOrder(
    workOrderId: string,
  ): Promise<void> {
    setDetailError("");

    try {
      const data =
        await getWorkOrder(workOrderId);

      setDetail(data);
    } catch (error) {
      setDetailError(
        error instanceof Error
          ? error.message
          : "Unable to load work order.",
      );
    }
  }

  async function reloadDetail() {
    if (!detail) {
      return;
    }

    await openWorkOrder(
      detail.workOrder.id,
    );

    load(query);
  }

  function handleSaved(
    workOrder: WorkOrder,
  ) {
    setShowCreate(false);

    setFilters({
      ...emptyFilters,
      search: workOrder.title,
    });

    load({
      ...emptyFilters,
      search: workOrder.title,
      page: 1,
      pageSize: query.pageSize,
    });
  }

  const summary =
    state.status === "ready"
      ? state.summary
      : null;

  const page =
    state.status === "ready"
      ? state.data
      : null;

  return (
    <section className="incident-page">
      <div className="incident-heading">
        <div className="page-heading">
          <h1>Work Orders</h1>

          <p>
            Coordinate incident remediation and engineer
            assignments.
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

          {canManage && (
            <button
              type="button"
              className="infra-button primary"
              onClick={() =>
                setShowCreate(true)
              }
            >
              <Plus size={18} />
              Create Work Order
            </button>
          )}
        </div>
      </div>

      {summary && (
        <div className="incident-summary-grid">
          <article>
            <span>Open</span>
            <strong>
              {summary.openCount}
            </strong>
          </article>

          <article>
            <span>Assigned</span>
            <strong>
              {summary.assignedCount}
            </strong>
          </article>

          <article>
            <span>In progress</span>
            <strong>
              {summary.inProgressCount}
            </strong>
          </article>

          <article>
            <span>Completed</span>
            <strong>
              {summary.completedCount}
            </strong>
          </article>

          <article>
            <span>Overdue</span>
            <strong>
              {summary.overdueCount}
            </strong>
          </article>
        </div>
      )}

      <article className="incident-panel">
        <div className="incident-panel-header">
          <div>
            <h2>Work Order Directory</h2>
            <p>
              Assignment, priority, due dates and status
            </p>
          </div>

          {page && (
            <span>
              {page.totalCount} work orders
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
            <label htmlFor="work-order-search">
              Search
            </label>

            <div className="incident-search">
              <Search size={17} />

              <input
                id="work-order-search"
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
            <label htmlFor="work-order-status-filter">
              Status
            </label>

            <select
              id="work-order-status-filter"
              value={filters.status}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  status:
                    event.target
                      .value as
                      | WorkOrderStatus
                      | "",
                })
              }
            >
              <option value="">All statuses</option>
              <option value="Open">Open</option>
              <option value="Assigned">Assigned</option>
              <option value="InProgress">In progress</option>
              <option value="Completed">Completed</option>
              <option value="Closed">Closed</option>
              <option value="Cancelled">Cancelled</option>
            </select>
          </div>

          <div className="incident-field">
            <label htmlFor="work-order-priority-filter">
              Priority
            </label>

            <select
              id="work-order-priority-filter"
              value={filters.priority}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  priority:
                    event.target
                      .value as
                      | WorkOrderPriority
                      | "",
                })
              }
            >
              <option value="">All priorities</option>
              <option value="Critical">Critical</option>
              <option value="High">High</option>
              <option value="Medium">Medium</option>
              <option value="Low">Low</option>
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
            Loading work orders...
          </div>
        )}

        {state.status === "error" && (
          <div
            className="incident-state"
            role="alert"
          >
            <h2>Unable to load work orders</h2>
            <p>{state.message}</p>

            <button
              type="button"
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
                    <th>Work order</th>
                    <th>Tower</th>
                    <th>Priority</th>
                    <th>Status</th>
                    <th>Assigned engineer</th>
                    <th>Due date</th>
                    <th>Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {state.data.items.map(
                    (workOrder) => (
                      <tr key={workOrder.id}>
                        <td>
                          <strong>
                            {workOrder.title}
                          </strong>
                        </td>

                        <td>
                          {workOrder.towerName}
                        </td>

                        <td>
                          <span
                            className={`priority-badge ${workOrder.priority.toLowerCase()}`}
                          >
                            {workOrder.priority}
                          </span>
                        </td>

                        <td>
                          <span
                            className={`status-badge ${workOrder.status.toLowerCase()}`}
                          >
                            {workOrder.status}
                          </span>
                        </td>

                        <td>
                          {workOrder.assignedEngineerName ??
                            "Unassigned"}
                        </td>

                        <td>
                          {workOrder.dueAtUtc
                            ? formatDate(
                                workOrder.dueAtUtc,
                              )
                            : "N/A"}
                        </td>

                        <td>
                          <button
                            type="button"
                            className="infra-button"
                            onClick={() =>
                              void openWorkOrder(
                                workOrder.id,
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
                            No work orders found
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
        <WorkOrderFormDialog
          incidents={incidents}
          engineers={engineers}
          onClose={() =>
            setShowCreate(false)
          }
          onSaved={handleSaved}
        />
      )}

      {detail && (
        <WorkOrderDetailsDialog
          detail={detail}
          engineers={engineers}
          currentUserId={currentUserId}
          canManage={canManage}
          canUpdate={canUpdate}
          onClose={() =>
            setDetail(null)
          }
          onUpdated={() =>
            void reloadDetail()
          }
        />
      )}
    </section>
  );
}
