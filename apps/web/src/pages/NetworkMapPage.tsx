import { useEffect, useMemo, useState } from "react";

import {
  MapPin,
  RadioTower,
  RefreshCw,
  Maximize,
  MousePointerClick,
} from "lucide-react";

import TowerMap from "../components/map/TowerMap";

import { getAllCellTowers } from "../services/cellTowerService";
import {
  getCurrentNetworkMetrics,
} from "../services/networkMonitoringService";

import type {
  CellTower,
  CellTowerStatus,
} from "../types/cellTower";

import type {
  TowerTelemetry,
} from "../types/networkMonitoring";

import "../styles/network-map.css";

type MapState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      towers: CellTower[];
      telemetryByTowerId:
        Map<string, TowerTelemetry>;
    };

const emptyTowers: CellTower[] = [];

const statusItems = [
  { label: "Operational", color: "#22c55e" },
  { label: "Degraded", color: "#f59e0b" },
  { label: "Offline", color: "#ef4444" },
  { label: "Unknown", color: "#64748b" },
];

export default function NetworkMapPage() {
  const [state, setState] = useState<MapState>({
    status: "loading",
  });

  const [refreshKey, setRefreshKey] = useState(0);
  const [fitKey, setFitKey] = useState(0);

  const [region, setRegion] = useState("");

  const [status, setStatus] =
    useState<CellTowerStatus | "">("");

  const [selectedId, setSelectedId] =
    useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();

    Promise.all([
      getAllCellTowers(controller.signal),
      getCurrentNetworkMetrics(
        controller.signal,
      ),
    ])
      .then(([towers, metrics]) => {
        if (!controller.signal.aborted) {
          setState({
            status: "ready",
            towers,
            telemetryByTowerId:
              new Map(
                metrics.towers.map(
                  (item) => [
                    item.towerId,
                    item,
                  ],
                ),
              ),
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
                : "Unable to load tower locations.",
          });
        }
      });

    return () => controller.abort();
  }, [refreshKey]);

  const towers =
    state.status === "ready"
      ? state.towers.map((tower) => {
          const telemetry =
            state.telemetryByTowerId.get(
              tower.id,
            );

          if (!telemetry) {
            return tower;
          }

          return {
            ...tower,
            status:
              telemetry.healthState,
          };
        })
      : emptyTowers;

  const regions = useMemo(
    () =>
      [...new Set(towers.map((tower) => tower.region))]
        .sort(),
    [towers],
  );

  const visibleTowers = useMemo(
    () =>
      towers.filter(
        (tower) =>
          (!region || tower.region === region) &&
          (!status || tower.status === status) &&
          Number.isFinite(tower.latitude) &&
          Number.isFinite(tower.longitude) &&
          Math.abs(tower.latitude) <= 90 &&
          Math.abs(tower.longitude) <= 180,
      ),
    [towers, region, status],
  );

  const selectedTower =
    visibleTowers.find(
      (tower) => tower.id === selectedId,
    ) ?? null;

  const selectedTelemetry =
    state.status === "ready" &&
    selectedTower
      ? state.telemetryByTowerId.get(
          selectedTower.id,
        ) ?? null
      : null;

  function refresh() {
    setState({ status: "loading" });
    setSelectedId(null);
    setRefreshKey((value) => value + 1);
  }

  return (
    <section className="network-map-page">
      <div className="map-page-heading">
        <div className="page-heading">
          <h1>Live Network Map</h1>

          <p>
            Explore simulated cell sites and their recorded
            network status across Sri Lanka.
          </p>
        </div>

        <button
          className="infra-button"
          onClick={refresh}
          disabled={state.status === "loading"}
        >
          <RefreshCw size={16} />
          Refresh
        </button>
      </div>

      {state.status === "loading" && (
        <div className="infra-state" role="status">
          Loading network locations...
        </div>
      )}

      {state.status === "error" && (
        <div className="infra-state" role="alert">
          <h2>Unable to load network map</h2>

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
          <div className="map-layout">
            <article className="map-panel">
              <div className="map-panel-header">
                <div>
                  <h2>Sri Lanka Network Map</h2>
                  <p>
                    Showing {visibleTowers.length} of{" "}
                    {towers.length} cell towers
                  </p>
                </div>

                <span className="map-simulation-badge">
                  Simulation
                </span>
              </div>

              <div className="map-filters">
                <select
                  aria-label="Filter towers by region"
                  value={region}
                  onChange={(event) => {
                    setSelectedId(null);
                    setRegion(event.target.value);
                  }}
                >
                  <option value="">All regions</option>

                  {regions.map((item) => (
                    <option key={item} value={item}>
                      {item}
                    </option>
                  ))}
                </select>

                <select
                  aria-label="Filter towers by status"
                  value={status}
                  onChange={(event) => {
                    setSelectedId(null);

                    setStatus(
                      event.target.value as
                        | CellTowerStatus
                        | "",
                    );
                  }}
                >
                  <option value="">All statuses</option>
                  <option value="Operational">Operational</option>
                  <option value="Degraded">Degraded</option>
                  <option value="Offline">Offline</option>
                  <option value="Unknown">Unknown</option>
                </select>

                <button
                  className="infra-button"
                  onClick={() =>
                    setFitKey((value) => value + 1)
                  }
                >
                  <Maximize size={16} />
                  Fit Map
                </button>

                <button
                  className="infra-button"
                  onClick={() => {
                    setRegion("");
                    setStatus("");
                    setSelectedId(null);
                  }}
                >
                  Reset
                </button>
              </div>

              <TowerMap
                towers={visibleTowers}
                selectedId={selectedTower?.id ?? null}
                fitKey={fitKey}
                onSelect={setSelectedId}
              />

              {visibleTowers.length === 0 && (
                <div className="map-empty-message">
                  No towers match the selected filters.
                </div>
              )}
            </article>

            <aside className="map-side-panel">
              <article className="map-panel">
                <div className="map-panel-header">
                  <div>
                    <h2>Tower Details</h2>
                    <p>Selected cell site</p>
                  </div>

                  <MapPin size={20} />
                </div>

                {selectedTower ? (
                  <div className="selected-tower">
                    <div className="selected-tower-icon">
                      <RadioTower size={26} />
                    </div>

                    <h3>{selectedTower.name}</h3>

                    <p className="selected-tower-code">
                      {selectedTower.towerCode}
                    </p>

                    <span
                      className={`tower-status ${selectedTower.status.toLowerCase()}`}
                    >
                      <span className="status-dot" />
                      {selectedTower.status}
                    </span>

                    <dl className="map-tower-details">
                      <div>
                        <dt>Region</dt>
                        <dd>{selectedTower.region}</dd>
                      </div>

                      <div>
                        <dt>Technology</dt>
                        <dd>{selectedTower.technology}</dd>
                      </div>

                      <div>
                        <dt>Latitude</dt>
                        <dd>
                          {selectedTower.latitude.toFixed(6)}
                        </dd>
                      </div>

                      <div>
                        <dt>Longitude</dt>
                        <dd>
                          {selectedTower.longitude.toFixed(6)}
                        </dd>
                      </div>

                      {selectedTelemetry && (
                        <>
                          <div>
                            <dt>Latency</dt>
                            <dd>
                              {selectedTelemetry.latencyMs.toFixed(
                                2,
                              )}
                              ms
                            </dd>
                          </div>

                          <div>
                            <dt>Utilization</dt>
                            <dd>
                              {selectedTelemetry.networkUtilizationPercent.toFixed(
                                2,
                              )}
                              %
                            </dd>
                          </div>

                          <div>
                            <dt>Availability</dt>
                            <dd>
                              {selectedTelemetry.availabilityPercent.toFixed(
                                2,
                              )}
                              %
                            </dd>
                          </div>
                        </>
                      )}
                    </dl>

                    {selectedTelemetry && (
                      <p className="map-simulated-note">
                        Simulated recorded health and
                        telemetry.
                      </p>
                    )}
                  </div>
                ) : (
                  <div className="map-selection-empty">
                    <MousePointerClick size={28} />

                    <p>
                      Select a tower marker or choose a tower
                      from the list below.
                    </p>
                  </div>
                )}
              </article>

              <article className="map-panel">
                <div className="map-panel-header">
                  <div>
                    <h2>Network Health</h2>
                    <p>Visible tower status</p>
                  </div>
                </div>

                <div className="map-legend">
                  {statusItems.map((item) => (
                    <div
                      className="map-legend-row"
                      key={item.label}
                    >
                      <span
                        className="map-legend-dot"
                        style={{ background: item.color }}
                      />

                      <span>{item.label}</span>

                      <strong>
                        {
                          visibleTowers.filter(
                            (tower) =>
                              tower.status === item.label,
                          ).length
                        }
                      </strong>
                    </div>
                  ))}
                </div>
              </article>
            </aside>
          </div>

          <article className="map-panel">
            <div className="map-panel-header">
              <div>
                <h2>Visible Cell Sites</h2>
                <p>Select a site to locate it on the map</p>
              </div>
            </div>

            <div className="map-tower-list">
              {visibleTowers.map((tower) => (
                <button
                  key={tower.id}
                  className={
                    `map-tower-list-item ${
                      selectedId === tower.id ? "selected" : ""
                    }`
                  }
                  onClick={() => setSelectedId(tower.id)}
                  aria-pressed={selectedId === tower.id}
                >
                  <RadioTower size={18} />

                  <div>
                    <strong>{tower.name}</strong>
                    <small>
                      {tower.towerCode} · {tower.region}
                    </small>
                  </div>

                  <span
                    className={`tower-status ${tower.status.toLowerCase()}`}
                  >
                    <span className="status-dot" />
                    {tower.status}
                  </span>
                </button>
              ))}

              {visibleTowers.length === 0 && (
                <p className="map-empty-message">
                  No cell sites to display.
                </p>
              )}
            </div>
          </article>
        </>
      )}
    </section>
  );
}