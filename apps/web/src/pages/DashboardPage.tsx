import {
  useEffect,
  useRef,
  useState,
} from "react";

import {
  RadioTower,
  CircleCheck,
  TriangleAlert,
  CircleX,
  ClipboardList,
  RefreshCw,
} from "lucide-react";

import { getAllCellTowers } from "../services/cellTowerService";
import {
  getIncidentDashboard,
  getWorkOrderDashboard,
} from "../services/incidentService";
import {
  getCurrentNetworkMetrics,
  getNetworkHealth,
} from "../services/networkMonitoringService";
import type { CellTower } from "../types/cellTower";
import type {
  CurrentNetworkMetrics,
  NetworkHealthSummary,
} from "../types/networkMonitoring";

import type {
  IncidentDashboardSummary,
  WorkOrderDashboardSummary,
} from "../types/incidentManagement";

import "../styles/dashboard.css";

type DashboardState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; towers: CellTower[] };

type TelemetryState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      current: CurrentNetworkMetrics;
      health: NetworkHealthSummary;
    };

type OperationsState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      incidents:
        IncidentDashboardSummary;
      workOrders:
        WorkOrderDashboardSummary;
    };

export default function DashboardPage() {
  const [state, setState] = useState<DashboardState>({
    status: "loading",
  });

  const [refreshKey, setRefreshKey] = useState(0);

  const [telemetryState, setTelemetryState] =
    useState<TelemetryState>({
      status: "loading",
    });

  const telemetryInFlightRef =
    useRef(false);

  const [operationsState, setOperationsState] =
    useState<OperationsState>({
      status: "loading",
    });

  const operationsInFlightRef =
    useRef(false);

  useEffect(() => {
    const controller = new AbortController();

    getAllCellTowers(controller.signal)
      .then((towers) => {
        if (!controller.signal.aborted) {
          setState({ status: "ready", towers });
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setState({
            status: "error",
            message:
              error instanceof Error
                ? error.message
                : "Unable to load network data.",
          });
        }
      });

    return () => controller.abort();
  }, [refreshKey]);

  useEffect(() => {
    const controller = new AbortController();

    async function loadOperations() {
      if (
        operationsInFlightRef.current ||
        controller.signal.aborted
      ) {
        return;
      }

      operationsInFlightRef.current = true;

      try {
        const [incidents, workOrders] =
          await Promise.all([
            getIncidentDashboard(
              controller.signal,
            ),
            getWorkOrderDashboard(
              controller.signal,
            ),
          ]);

        if (!controller.signal.aborted) {
          setOperationsState({
            status: "ready",
            incidents,
            workOrders,
          });
        }
      } catch (error) {
        if (!controller.signal.aborted) {
          setOperationsState({
            status: "error",
            message:
              error instanceof Error
                ? error.message
                : "Unable to load incident operations.",
          });
        }
      } finally {
        operationsInFlightRef.current = false;
      }
    }

    queueMicrotask(() =>
      void loadOperations(),
    );

    const interval = window.setInterval(
      () => void loadOperations(),
      30_000,
    );

    return () => {
      controller.abort();
      window.clearInterval(interval);
    };
  }, [refreshKey]);

  useEffect(() => {
    const controller = new AbortController();

    async function loadTelemetry() {
      if (
        telemetryInFlightRef.current ||
        controller.signal.aborted
      ) {
        return;
      }

      telemetryInFlightRef.current = true;

      try {
        const [current, health] =
          await Promise.all([
            getCurrentNetworkMetrics(
              controller.signal,
            ),
            getNetworkHealth(
              controller.signal,
            ),
          ]);

        if (!controller.signal.aborted) {
          setTelemetryState({
            status: "ready",
            current,
            health,
          });
        }
      } catch (error) {
        if (!controller.signal.aborted) {
          setTelemetryState({
            status: "error",
            message:
              error instanceof Error
                ? error.message
                : "Unable to load telemetry.",
          });
        }
      } finally {
        telemetryInFlightRef.current = false;
      }
    }

    void loadTelemetry();

    const interval = window.setInterval(
      () => void loadTelemetry(),
      30_000,
    );

    return () => {
      controller.abort();
      window.clearInterval(interval);
    };
  }, [refreshKey]);

  function refresh() {
    setState({ status: "loading" });
    setRefreshKey((value) => value + 1);
  }

  const towers =
    state.status === "ready" ? state.towers : [];

  const total = towers.length;

  const operational = towers.filter(
    (tower) => tower.status === "Operational",
  ).length;

  const degraded = towers.filter(
    (tower) => tower.status === "Degraded",
  ).length;

  const offline = towers.filter(
    (tower) => tower.status === "Offline",
  ).length;

  const unknown = total - operational - degraded - offline;

  const operationalRate =
    total > 0 ? (operational / total) * 100 : 0;

  const degradedEnd =
    total > 0 ? ((operational + degraded) / total) * 100 : 0;

  const offlineEnd =
    total > 0
      ? ((operational + degraded + offline) / total) * 100
      : 0;

  const donutBackground =
    total > 0
      ? `conic-gradient(
          var(--success) 0% ${operationalRate}%,
          var(--warning) ${operationalRate}% ${degradedEnd}%,
          var(--danger) ${degradedEnd}% ${offlineEnd}%,
          var(--unknown) ${offlineEnd}% 100%
        )`
      : "var(--border)";

  const statusItems = [
    {
      label: "Operational",
      value: operational,
      color: "var(--success)",
    },
    {
      label: "Degraded",
      value: degraded,
      color: "var(--warning)",
    },
    {
      label: "Offline",
      value: offline,
      color: "var(--danger)",
    },
    {
      label: "Unknown",
      value: unknown,
      color: "var(--unknown)",
    },
  ];

  const metrics = [
    {
      label: "Total Towers",
      value: total,
      icon: RadioTower,
      color: "var(--primary)",
      description: "Registered cell sites",
    },
    {
      label: "Operational",
      value: operational,
      icon: CircleCheck,
      color: "var(--success)",
      description: "Healthy network sites",
    },
    {
      label: "Degraded",
      value: degraded,
      icon: TriangleAlert,
      color: "var(--warning)",
      description: "Reduced performance",
    },
    {
      label: "Offline",
      value: offline,
      icon: CircleX,
      color: "var(--danger)",
      description: "Unavailable network sites",
    },
    {
      label: "Active Incidents",
      value:
        operationsState.status === "ready"
          ? operationsState.incidents
              .activeIncidentCount
          : "-",
      icon: TriangleAlert,
      color: "var(--warning)",
      description:
        "Open incident lifecycle records",
    },
    {
      label: "Pending Work Orders",
      value:
        operationsState.status === "ready"
          ? operationsState.workOrders
              .openCount +
            operationsState.workOrders
              .assignedCount +
            operationsState.workOrders
              .inProgressCount
          : "-",
      icon: ClipboardList,
      color: "var(--primary)",
      description:
        "Active remediation assignments",
    },
  ];

  const regions = [...new Set(towers.map((tower) => tower.region))]
    .sort()
    .map((region) => {
      const regionalTowers = towers.filter(
        (tower) => tower.region === region,
      );

      return {
        region,
        total: regionalTowers.length,
        operational: regionalTowers.filter(
          (tower) => tower.status === "Operational",
        ).length,
        degraded: regionalTowers.filter(
          (tower) => tower.status === "Degraded",
        ).length,
        offline: regionalTowers.filter(
          (tower) => tower.status === "Offline",
        ).length,
      };
    });

  const telemetry =
    telemetryState.status === "ready"
      ? telemetryState
      : null;

  const latestTelemetry = telemetry?.current.towers ?? [];

  const averageLatency =
    latestTelemetry.length === 0
      ? 0
      : latestTelemetry.reduce(
          (sum, item) =>
            sum + item.latencyMs,
          0,
        ) / latestTelemetry.length;

  const averagePacketLoss =
    latestTelemetry.length === 0
      ? 0
      : latestTelemetry.reduce(
          (sum, item) =>
            sum +
            item.packetLossPercent,
          0,
        ) / latestTelemetry.length;

  const averageUtilization =
    latestTelemetry.length === 0
      ? 0
      : latestTelemetry.reduce(
          (sum, item) =>
            sum +
            item.networkUtilizationPercent,
          0,
        ) / latestTelemetry.length;

  const averageAvailability =
    latestTelemetry.length === 0
      ? 0
      : latestTelemetry.reduce(
          (sum, item) =>
            sum +
            item.availabilityPercent,
          0,
        ) / latestTelemetry.length;

  return (
    <section className="dashboard-page">
      <div className="dashboard-heading">
        <div className="page-heading">
          <h1>Network Overview</h1>
          <p>
            Monitor infrastructure and network health across Sri Lanka.
          </p>
        </div>

        <button
          className="dashboard-refresh"
          onClick={refresh}
          disabled={state.status === "loading"}
        >
          <RefreshCw size={17} />
          Refresh
        </button>
      </div>

      {state.status === "loading" && (
        <div className="dashboard-state" role="status">
          Loading network data...
        </div>
      )}

      {state.status === "error" && (
        <div className="dashboard-state dashboard-error" role="alert">
          <TriangleAlert size={28} />
          <h2>Unable to load network data</h2>
          <p>{state.message}</p>
          <button className="dashboard-refresh" onClick={refresh}>
            Try again
          </button>
        </div>
      )}

      {state.status === "ready" && (
        <>
          <div className="dashboard-metrics">
            {metrics.map((metric) => {
              const Icon = metric.icon;

              return (
                <article className="metric-card" key={metric.label}>
                  <div className="metric-top">
                    <span>{metric.label}</span>

                    <div
                      className="metric-icon"
                      style={{ color: metric.color }}
                    >
                      <Icon size={22} />
                    </div>

                    {telemetry && (
                      <article className="dashboard-panel">
                        <h2>Latest Simulated Telemetry</h2>
                        <p className="panel-description">
                          Current synthetic KPI averages across
                          recorded towers
                        </p>

                        <div className="dashboard-telemetry-grid">
                          <div>
                            <span>Latency</span>
                            <strong>
                              {averageLatency.toFixed(2)} ms
                            </strong>
                          </div>

                          <div>
                            <span>Packet loss</span>
                            <strong>
                              {averagePacketLoss.toFixed(2)} %
                            </strong>
                          </div>

                          <div>
                            <span>Utilization</span>
                            <strong>
                              {averageUtilization.toFixed(2)} %
                            </strong>
                          </div>

                          <div>
                            <span>Availability</span>
                            <strong>
                              {averageAvailability.toFixed(2)} %
                            </strong>
                          </div>
                        </div>

                        <p className="dashboard-simulated-note">
                          Simulated telemetry only — not a real
                          telecom operator network.
                        </p>
                      </article>
                    )}

                    {telemetryState.status === "error" && (
                      <div
                        className="dashboard-state dashboard-error"
                        role="alert"
                      >
                        <p>{telemetryState.message}</p>
                      </div>
                    )}
                  </div>

                  <strong
                    className="metric-value"
                    style={{ color: metric.color }}
                  >
                    {metric.value}
                  </strong>

                  <p>{metric.description}</p>
                </article>
              );
            })}
          </div>

          {operationsState.status === "error" && (
            <div
              className="dashboard-state dashboard-error"
              role="alert"
            >
              <p>{operationsState.message}</p>
            </div>
          )}

          <div className="dashboard-panels">
            <article className="dashboard-panel">
              <h2>Network Health</h2>
              <p className="panel-description">
                Cell tower status distribution
              </p>

              <div className="health-content">
                <div
                  className="health-donut"
                  style={{ background: donutBackground }}
                  aria-hidden="true"
                >
                  <div className="donut-center">
                    <strong>{total}</strong>
                    <span>Total towers</span>
                  </div>
                </div>

                <div className="health-legend">
                  {statusItems.map((item) => (
                    <div className="legend-item" key={item.label}>
                      <span
                        className="legend-dot"
                        style={{ background: item.color }}
                      />

                      <span>{item.label}</span>
                      <strong>{item.value}</strong>
                    </div>
                  ))}
                </div>
              </div>

              <div className="operational-rate">
                <span>Operational tower rate</span>
                <strong>
                  {total > 0
                    ? `${operationalRate.toFixed(2)}%`
                    : "N/A"}
                </strong>
              </div>
            </article>

            <article className="dashboard-panel">
              <h2>Towers by Region</h2>
              <p className="panel-description">
                Registered towers by region
              </p>

              <div className="region-list">
                {regions.length === 0 && <p>No towers registered.</p>}

                {regions.map((region) => (
                  <div className="region-item" key={region.region}>
                    <div className="region-label">
                      <span>{region.region}</span>
                      <strong>{region.total}</strong>
                    </div>

                    <div className="region-track">
                      <div
                        className="region-fill"
                        style={{
                          width: `${(region.total / total) * 100}%`,
                        }}
                      />
                    </div>
                  </div>
                ))}
              </div>
            </article>
          </div>

          <article className="dashboard-panel">
            <h2>Regional Infrastructure Breakdown</h2>
            <p className="panel-description">
              Network status across registered regions
            </p>

            <div className="dashboard-table-wrapper">
              <table className="dashboard-table">
                <thead>
                  <tr>
                    <th>Region</th>
                    <th>Total Towers</th>
                    <th>Operational</th>
                    <th>Degraded</th>
                    <th>Offline</th>
                    <th>Unknown</th>
                  </tr>
                </thead>

                <tbody>
                  {regions.map((region) => (
                    <tr key={region.region}>
                      <td>{region.region}</td>
                      <td>{region.total}</td>
                      <td className="status-success">
                        {region.operational}
                      </td>
                      <td className="status-warning">
                        {region.degraded}
                      </td>
                      <td className="status-danger">
                        {region.offline}
                      </td>
                      <td>
                        {region.total -
                          region.operational -
                          region.degraded -
                          region.offline}
                      </td>
                    </tr>
                  ))}
                  {regions.length === 0 && (
                    <tr>
                      <td colSpan={6}>No regional data available.</td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </article>
        </>
      )}
    </section>
  );
}