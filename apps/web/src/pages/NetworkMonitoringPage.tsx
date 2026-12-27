import {
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";

import {
  CircleCheck,
  Gauge,
  RadioTower,
  RefreshCw,
  TriangleAlert,
} from "lucide-react";

import { useAuth } from "../auth/AuthContext";

import TopologyGraph from "../components/monitoring/TopologyGraph";
import HistoryChart from "../components/monitoring/HistoryChart";

import {
  getCurrentNetworkMetrics,
  getNetworkHealth,
  getNetworkTopology,
  getRegionalKpis,
  getSimulationStatus,
  getTowerTelemetryHistory,
  runSimulation,
  startSimulation,
  stopSimulation,
} from "../services/networkMonitoringService";

import type {
  CurrentNetworkMetrics,
  NetworkHealthSummary,
  NetworkTopology,
  RegionalKpi,
  SimulationStatus,
  TelemetryHistoryPage,
} from "../types/networkMonitoring";

import "../styles/network-monitoring.css";

interface MonitoringData {
  current: CurrentNetworkMetrics;
  topology: NetworkTopology;
  regions: RegionalKpi[];
  health: NetworkHealthSummary;
  simulation: SimulationStatus;
}

type MonitoringState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; data: MonitoringData };

type HistoryState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; data: TelemetryHistoryPage };

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function NetworkMonitoringPage() {
  const { hasRole } = useAuth();

  const canControl =
    hasRole("SystemAdministrator");

  const [state, setState] =
    useState<MonitoringState>({
      status: "loading",
    });

  const [history, setHistory] =
    useState<HistoryState>({
      status: "loading",
    });

  const [region, setRegion] = useState("");
  const [health, setHealth] = useState("");
  const [selectedNodeId, setSelectedNodeId] =
    useState<string | null>(null);
  const [selectedTowerId, setSelectedTowerId] =
    useState<string | null>(null);
  const [controlBusy, setControlBusy] =
    useState(false);
  const [controlError, setControlError] =
    useState("");

  const inFlightRef = useRef(false);

  async function loadData(
    signal?: AbortSignal,
  ): Promise<void> {
    if (inFlightRef.current) {
      return;
    }

    inFlightRef.current = true;

    try {
      const [
        current,
        topology,
        regions,
        healthSummary,
        simulation,
      ] = await Promise.all([
        getCurrentNetworkMetrics(signal),
        getNetworkTopology(signal),
        getRegionalKpis(signal),
        getNetworkHealth(signal),
        getSimulationStatus(signal),
      ]);

      if (signal?.aborted) {
        return;
      }

      setState({
        status: "ready",
        data: {
          current,
          topology,
          regions,
          health: healthSummary,
          simulation,
        },
      });

      setSelectedTowerId((currentId) =>
        currentId ??
          current.towers[0]?.towerId ??
          topology.nodes.find(
            (node) => node.towerId,
          )?.towerId ??
          null,
      );
    } catch (error) {
      if (!signal?.aborted) {
        setState({
          status: "error",
          message:
            error instanceof Error
              ? error.message
              : "Unable to load network monitoring.",
        });
      }
    } finally {
      inFlightRef.current = false;
    }
  }

  useEffect(() => {
    const controller = new AbortController();

    queueMicrotask(() =>
      void loadData(controller.signal),
    );

    const interval = window.setInterval(() => {
      void loadData();
    }, 30_000);

    return () => {
      controller.abort();
      window.clearInterval(interval);
    };
  }, []);

  useEffect(() => {
    if (!selectedTowerId) {
      queueMicrotask(() =>
        setHistory({
          status: "ready",
          data: {
            items: [],
            page: 1,
            pageSize: 100,
            totalCount: 0,
            totalPages: 0,
          },
        }),
      );

      return;
    }

    const controller = new AbortController();

    queueMicrotask(() =>
      setHistory({
        status: "loading",
      }),
    );

    getTowerTelemetryHistory(
      selectedTowerId,
      1,
      100,
      undefined,
      undefined,
      controller.signal,
    )
      .then((data) => {
        if (!controller.signal.aborted) {
          setHistory({
            status: "ready",
            data,
          });
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setHistory({
            status: "error",
            message:
              error instanceof Error
                ? error.message
                : "Unable to load telemetry history.",
          });
        }
      });

    return () => controller.abort();
  }, [selectedTowerId]);

  const currentMetrics =
    state.status === "ready"
      ? state.data.current
      : null;

  const topology =
    state.status === "ready"
      ? state.data.topology
      : null;

  const regions =
    state.status === "ready"
      ? state.data.regions
      : [];

  const healthSummary =
    state.status === "ready"
      ? state.data.health
      : null;

  const simulation =
    state.status === "ready"
      ? state.data.simulation
      : null;

  const regionsList = useMemo(
    () =>
      topology
        ? [...new Set(
            topology.nodes.map(
              (node) => node.region,
            ),
          )].sort()
        : [],
    [topology],
  );

  const visibleNodes = useMemo(
    () =>
      topology?.nodes.filter(
        (node) =>
          (!region ||
            node.region === region) &&
          (!health ||
            node.healthState === health),
      ) ?? [],
    [topology, region, health],
  );

  const visibleNodeIds = useMemo(
    () =>
      new Set(
        visibleNodes.map(
          (node) => node.id,
        ),
      ),
    [visibleNodes],
  );

  const visibleLinks =
    topology?.links.filter(
      (link) =>
        visibleNodeIds.has(
          link.sourceNodeId,
        ) &&
        visibleNodeIds.has(
          link.targetNodeId,
        ),
    ) ?? [];

  const selectedNode =
    topology?.nodes.find(
      (node) =>
        node.id === selectedNodeId,
    ) ?? null;

  const selectedTelemetry =
    currentMetrics?.towers.find(
      (item) =>
        item.towerId ===
        selectedTowerId,
    ) ?? null;

  const historyItems =
    history.status === "ready"
      ? history.data.items
      : [];

  async function handleControl(
    action: "start" | "stop" | "run",
  ): Promise<void> {
    if (controlBusy) {
      return;
    }

    setControlBusy(true);
    setControlError("");

    try {
      if (action === "start") {
        await startSimulation();
      } else if (action === "stop") {
        await stopSimulation();
      } else {
        await runSimulation();
      }

      const status =
        await getSimulationStatus();

      setState((current) =>
        current.status === "ready"
          ? {
              status: "ready",
              data: {
                ...current.data,
                simulation: status,
              },
            }
          : current,
      );
    } catch (error) {
      setControlError(
        error instanceof Error
          ? error.message
          : "Unable to update simulation.",
      );
    } finally {
      setControlBusy(false);
    }
  }

  function refresh() {
    setState({
      status: "loading",
    });

    void loadData();
  }

  return (
    <section className="network-monitoring-page">
      <div className="monitoring-heading">
        <div className="page-heading">
          <h1>Network Monitoring</h1>
          <p>
            Simulated telecom telemetry, topology and
            regional performance.
          </p>
        </div>

        <button
          className="infra-button"
          onClick={refresh}
          disabled={
            state.status === "loading"
          }
        >
          <RefreshCw size={16} />
          Refresh
        </button>
      </div>

      {state.status === "loading" && (
        <div
          className="monitoring-state"
          role="status"
        >
          Loading network monitoring...
        </div>
      )}

      {state.status === "error" && (
        <div
          className="monitoring-state"
          role="alert"
        >
          <TriangleAlert size={28} />
          <h2>Unable to load monitoring</h2>
          <p>{state.message}</p>
          <button
            className="infra-button"
            onClick={refresh}
          >
            Try again
          </button>
        </div>
      )}

      {state.status === "ready" && (
        <>
          <div className="monitoring-simulation-banner">
            <div>
              <strong>
                Simulated network data
              </strong>
              <span>
                Generated telemetry and topology are
                synthetic and do not represent a real
                telecom operator.
              </span>
            </div>

            {simulation && (
              <div className="simulation-status">
                <span
                  className={
                    simulation.enabled
                      ? "active"
                      : "inactive"
                  }
                >
                  {simulation.enabled
                    ? "Running"
                    : "Stopped"}
                </span>

                {simulation.lastRunAtUtc && (
                  <small>
                    Last run{" "}
                    {formatDate(
                      simulation.lastRunAtUtc,
                    )}
                  </small>
                )}
              </div>
            )}
          </div>

          {canControl && simulation && (
            <article className="monitoring-control-panel">
              <div>
                <h2>Simulation Control</h2>
                <p>
                  Interval {simulation.intervalSeconds}s ·
                  retention {simulation.retentionDays} days
                </p>
              </div>

              <div className="monitoring-control-actions">
                <button
                  className="infra-button primary"
                  disabled={
                    controlBusy ||
                    simulation.enabled ||
                    !simulation.isAllowed
                  }
                  onClick={() =>
                    void handleControl("start")
                  }
                >
                  Start
                </button>

                <button
                  className="infra-button"
                  disabled={
                    controlBusy ||
                    !simulation.enabled
                  }
                  onClick={() =>
                    void handleControl("stop")
                  }
                >
                  Stop
                </button>

                <button
                  className="infra-button"
                  disabled={
                    controlBusy ||
                    !simulation.isAllowed
                  }
                  onClick={() =>
                    void handleControl("run")
                  }
                >
                  Run once
                </button>
              </div>

              {controlError && (
                <div
                  className="monitoring-error"
                  role="alert"
                >
                  {controlError}
                </div>
              )}
            </article>
          )}

          {healthSummary && (
            <div className="monitoring-kpi-grid">
              <article className="monitoring-kpi">
                <RadioTower size={22} />
                <span>Total towers</span>
                <strong>
                  {healthSummary.totalTowers}
                </strong>
              </article>

              <article className="monitoring-kpi">
                <CircleCheck size={22} />
                <span>Operational</span>
                <strong>
                  {
                    healthSummary
                      .operationalTowers
                  }
                </strong>
              </article>

              <article className="monitoring-kpi">
                <TriangleAlert size={22} />
                <span>Degraded / offline</span>
                <strong>
                  {
                    healthSummary
                      .degradedTowers +
                    healthSummary
                      .offlineTowers
                  }
                </strong>
              </article>

              <article className="monitoring-kpi">
                <Gauge size={22} />
                <span>Availability</span>
                <strong>
                  {healthSummary
                    .averageAvailabilityPercent
                    .toFixed(2)}
                  %
                </strong>
              </article>
            </div>
          )}

          <article className="monitoring-panel">
            <div className="monitoring-panel-header">
              <div>
                <h2>Network Topology</h2>
                <p>
                  Simulated backhaul links and node health
                </p>
              </div>

              <div className="monitoring-filter-row">
                <select
                  aria-label="Filter topology region"
                  value={region}
                  onChange={(event) =>
                    setRegion(
                      event.target.value,
                    )
                  }
                >
                  <option value="">
                    All regions
                  </option>

                  {regionsList.map((item) => (
                    <option
                      key={item}
                      value={item}
                    >
                      {item}
                    </option>
                  ))}
                </select>

                <select
                  aria-label="Filter topology health"
                  value={health}
                  onChange={(event) =>
                    setHealth(
                      event.target.value,
                    )
                  }
                >
                  <option value="">
                    All health states
                  </option>
                  <option value="Operational">
                    Operational
                  </option>
                  <option value="Degraded">
                    Degraded
                  </option>
                  <option value="Offline">
                    Offline
                  </option>
                </select>
              </div>
            </div>

            <div className="topology-layout">
              <TopologyGraph
                nodes={visibleNodes}
                links={visibleLinks}
                selectedNodeId={
                  selectedNodeId
                }
                onSelect={(id) => {
                  setSelectedNodeId(id);

                  const node =
                    topology?.nodes.find(
                      (item) =>
                        item.id === id,
                    );

                  if (node?.towerId) {
                    setSelectedTowerId(
                      node.towerId,
                    );
                  }
                }}
              />

              <aside className="topology-details">
                {selectedNode ? (
                  <>
                    <h3>
                      {selectedNode.name}
                    </h3>

                    <span
                      className={`health-badge ${selectedNode.healthState.toLowerCase()}`}
                    >
                      {
                        selectedNode.healthState
                      }
                    </span>

                    <dl>
                      <div>
                        <dt>Region</dt>
                        <dd>
                          {selectedNode.region}
                        </dd>
                      </div>

                      <div>
                        <dt>Technology</dt>
                        <dd>
                          {
                            selectedNode
                              .technology
                          }
                        </dd>
                      </div>

                      <div>
                        <dt>Coordinates</dt>
                        <dd>
                          {selectedNode.latitude.toFixed(
                            4,
                          )}
                          ,{" "}
                          {selectedNode.longitude.toFixed(
                            4,
                          )}
                        </dd>
                      </div>
                    </dl>
                  </>
                ) : (
                  <p>
                    Select a topology node to view details.
                  </p>
                )}
              </aside>
            </div>
          </article>

          <article className="monitoring-panel">
            <div className="monitoring-panel-header">
              <div>
                <h2>Telemetry History</h2>
                <p>
                  Historical simulated tower KPI samples
                </p>
              </div>

              <select
                aria-label="Select telemetry tower"
                value={
                  selectedTowerId ?? ""
                }
                onChange={(event) =>
                  setSelectedTowerId(
                    event.target.value ||
                      null,
                  )
                }
              >
                <option value="">
                  Select tower
                </option>

                {currentMetrics?.towers.map(
                  (item) => (
                    <option
                      key={item.towerId}
                      value={item.towerId}
                    >
                      {item.towerName} ·{" "}
                      {item.towerCode}
                    </option>
                  ),
                )}
              </select>
            </div>

            {selectedTelemetry && (
              <div className="monitoring-current-kpis">
                <span>
                  Latency{" "}
                  <strong>
                    {selectedTelemetry.latencyMs.toFixed(
                      2,
                    )}
                    ms
                  </strong>
                </span>

                <span>
                  Packet loss{" "}
                  <strong>
                    {selectedTelemetry.packetLossPercent.toFixed(
                      2,
                    )}
                    %
                  </strong>
                </span>

                <span>
                  Download{" "}
                  <strong>
                    {selectedTelemetry.downloadMbps.toFixed(
                      2,
                    )}
                    Mbps
                  </strong>
                </span>

                <span>
                  Upload{" "}
                  <strong>
                    {selectedTelemetry.uploadMbps.toFixed(
                      2,
                    )}
                    Mbps
                  </strong>
                </span>

                <span>
                  RSRP{" "}
                  <strong>
                    {selectedTelemetry.rsrpDbm.toFixed(
                      2,
                    )}
                    dBm
                  </strong>
                </span>

                <span>
                  RSRQ{" "}
                  <strong>
                    {selectedTelemetry.rsrqDb.toFixed(
                      2,
                    )}
                    dB
                  </strong>
                </span>

                <span>
                  SINR{" "}
                  <strong>
                    {selectedTelemetry.sinrDb.toFixed(
                      2,
                    )}
                    dB
                  </strong>
                </span>

                <span>
                  Devices{" "}
                  <strong>
                    {
                      selectedTelemetry
                        .connectedDeviceCount
                    }
                  </strong>
                </span>
              </div>
            )}

            {history.status === "loading" && (
              <div className="monitoring-chart-empty">
                Loading telemetry history...
              </div>
            )}

            {history.status === "error" && (
              <div
                className="monitoring-chart-empty"
                role="alert"
              >
                {history.message}
              </div>
            )}

            {history.status === "ready" && (
              <div className="monitoring-chart-grid">
                <HistoryChart
                  items={historyItems}
                  metric="latencyMs"
                  label="Latency"
                  unit="ms"
                />

                <HistoryChart
                  items={historyItems}
                  metric="packetLossPercent"
                  label="Packet loss"
                  unit="%"
                />

                <HistoryChart
                  items={historyItems}
                  metric="networkUtilizationPercent"
                  label="Utilization"
                  unit="%"
                />

                <HistoryChart
                  items={historyItems}
                  metric="availabilityPercent"
                  label="Availability"
                  unit="%"
                />
              </div>
            )}
          </article>

          <article className="monitoring-panel">
            <div className="monitoring-panel-header">
              <div>
                <h2>Regional Performance</h2>
                <p>
                  Simulated KPI comparison by region
                </p>
              </div>
            </div>

            <div className="monitoring-table-scroll">
              <table className="monitoring-table">
                <thead>
                  <tr>
                    <th>Region</th>
                    <th>Towers</th>
                    <th>Latency</th>
                    <th>Packet loss</th>
                    <th>Download</th>
                    <th>Upload</th>
                    <th>Utilization</th>
                    <th>Availability</th>
                    <th>Health</th>
                  </tr>
                </thead>

                <tbody>
                  {regions.map((item) => (
                    <tr key={item.region}>
                      <td>{item.region}</td>
                      <td>{item.towerCount}</td>
                      <td>
                        {item.averageLatencyMs.toFixed(
                          2,
                        )}
                        ms
                      </td>
                      <td>
                        {item.averagePacketLossPercent.toFixed(
                          2,
                        )}
                        %
                      </td>
                      <td>
                        {item.averageDownloadMbps.toFixed(
                          2,
                        )}
                        Mbps
                      </td>
                      <td>
                        {item.averageUploadMbps.toFixed(
                          2,
                        )}
                        Mbps
                      </td>
                      <td>
                        {item.averageNetworkUtilizationPercent.toFixed(
                          2,
                        )}
                        %
                      </td>
                      <td>
                        {item.averageAvailabilityPercent.toFixed(
                          2,
                        )}
                        %
                      </td>
                      <td>
                        <span
                          className={`health-badge ${item.healthState.toLowerCase()}`}
                        >
                          {item.healthState}
                        </span>
                      </td>
                    </tr>
                  ))}

                  {regions.length === 0 && (
                    <tr>
                      <td colSpan={9}>
                        No regional KPI data available.
                      </td>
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
