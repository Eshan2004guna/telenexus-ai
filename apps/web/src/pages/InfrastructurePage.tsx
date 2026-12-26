import { useEffect, useState } from "react";

import {
  Search,
  RadioTower,
  RefreshCw,
  ChevronLeft,
  ChevronRight,
  Plus,
  Pencil,
  Eye,
  Trash2,
} from "lucide-react";

import { getCellTowers } from "../services/cellTowerService";

import { useTowerPermissions } from "../auth/useTowerPermissions";

import TowerFormDialog from "../components/towers/TowerFormDialog";
import TowerRecordDialog from "../components/towers/TowerRecordDialog";

import type {
  CellTower,
  CellTowerStatus,
  PagedResult,
} from "../types/cellTower";

import "../styles/infrastructure.css";

const regions = [
  "Western",
  "Central",
  "Southern",
  "Northern",
  "Eastern",
  "North Western",
  "North Central",
  "Uva",
  "Sabaragamuwa",
];

interface Filters {
  search: string;
  region: string;
  status: CellTowerStatus | "";
}

interface TowerQuery extends Filters {
  page: number;
  pageSize: number;
}

const emptyFilters: Filters = {
  search: "",
  region: "",
  status: "",
};

type PageState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; data: PagedResult<CellTower> };

type EditorState =
  | { mode: "create" }
  | { mode: "edit"; tower: CellTower }
  | null;

type RecordState =
  | {
      mode: "details" | "delete";
      tower: CellTower;
    }
  | null;

export default function InfrastructurePage() {
  const { canWrite, canDelete } =
    useTowerPermissions();

  const [filters, setFilters] =
    useState<Filters>(emptyFilters);

  const [query, setQuery] = useState<TowerQuery>({
    ...emptyFilters,
    page: 1,
    pageSize: 10,
  });

  const [state, setState] = useState<PageState>({
    status: "loading",
  });

  const [editor, setEditor] =
    useState<EditorState>(null);

  const [record, setRecord] =
    useState<RecordState>(null);

  const [notice, setNotice] = useState("");

  useEffect(() => {
    const controller = new AbortController();

    getCellTowers(
      query.page,
      query.pageSize,
      controller.signal,
      query,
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
                : "Unable to load infrastructure.",
          });
        }
      });

    return () => controller.abort();
  }, [query]);

  function load(nextQuery: TowerQuery) {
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

  function handleTowerSaved(tower: CellTower) {
    setNotice(
      editor?.mode === "edit"
        ? "Cell tower updated successfully."
        : "Cell tower created successfully.",
    );

    const nextFilters: Filters = {
      search: tower.towerCode,
      region: "",
      status: "",
    };

    setEditor(null);
    setFilters(nextFilters);

    load({
      ...nextFilters,
      page: 1,
      pageSize: query.pageSize,
    });
  }

  function handleTowerDeleted() {
    setRecord(null);

    setNotice("Cell tower deleted successfully.");

    load({
      ...query,
      page: 1,
    });
  }

  function openEditor(tower: CellTower) {
    if (!canWrite) {
      return;
    }

    setNotice("");
    setRecord(null);

    setEditor({
      mode: "edit",
      tower,
    });
  }

  return (
    <section className="infrastructure-page">
      <div className="infra-heading">
        <div className="page-heading">
          <h1>Infrastructure</h1>

          <p>
            Manage cell sites and monitor network
            infrastructure across Sri Lanka.
          </p>
        </div>

        <div className="infra-heading-actions">
          <button
            className="infra-button"
            onClick={() => load(query)}
            disabled={state.status === "loading"}
          >
            <RefreshCw size={16} />
            Refresh
          </button>

          {canWrite && (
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
              Add Tower
            </button>
          )}
        </div>
      </div>

      {notice && (
        <div
          className="infra-success-notice"
          role="status"
        >
          {notice}
        </div>
      )}

      <article className="infra-panel">
        <div className="infra-panel-header">
          <div className="infra-panel-title">
            <RadioTower size={20} />

            <h2>Cell Towers</h2>
          </div>

          {state.status === "ready" && (
            <span className="infra-count">
              {state.data.totalCount} towers
            </span>
          )}
        </div>

        <form
          className="infra-filters"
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
          <div className="infra-field">
            <label htmlFor="tower-search">
              Search
            </label>

            <div className="infra-search">
              <Search size={17} />

              <input
                id="tower-search"
                placeholder="Search name or tower code..."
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

          <div className="infra-field">
            <label htmlFor="tower-region">
              Region
            </label>

            <select
              id="tower-region"
              value={filters.region}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  region: event.target.value,
                })
              }
            >
              <option value="">
                All regions
              </option>

              {regions.map((region) => (
                <option
                  key={region}
                  value={region}
                >
                  {region}
                </option>
              ))}
            </select>
          </div>

          <div className="infra-field">
            <label htmlFor="tower-status">
              Status
            </label>

            <select
              id="tower-status"
              value={filters.status}
              onChange={(event) =>
                setFilters({
                  ...filters,
                  status: event.target.value as
                    | CellTowerStatus
                    | "",
                })
              }
            >
              <option value="">
                All statuses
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

              <option value="Unknown">
                Unknown
              </option>
            </select>
          </div>

          <div className="infra-filter-actions">
            <button
              className="infra-button primary"
              type="submit"
            >
              Apply filters
            </button>

            <button
              className="infra-button"
              type="button"
              onClick={resetFilters}
            >
              Reset
            </button>
          </div>
        </form>

        {state.status === "loading" && (
          <div
            className="infra-state"
            role="status"
          >
            Loading cell towers...
          </div>
        )}

        {state.status === "error" && (
          <div
            className="infra-state"
            role="alert"
          >
            <h2>Unable to load infrastructure</h2>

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
            <div className="infra-table-scroll">
              <table className="infra-table">
                <thead>
                  <tr>
                    <th>Asset</th>
                    <th>Region</th>
                    <th>Technology</th>
                    <th>Status</th>
                    <th>Latitude</th>
                    <th>Longitude</th>
                    <th>Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {state.data.items.map((tower) => (
                    <tr key={tower.id}>
                      <td>
                        <div className="tower-asset">
                          <div className="tower-icon">
                            <RadioTower size={18} />
                          </div>

                          <div>
                            <strong>
                              {tower.name}
                            </strong>

                            <small>
                              {tower.towerCode}
                            </small>
                          </div>
                        </div>
                      </td>

                      <td>{tower.region}</td>

                      <td>{tower.technology}</td>

                      <td>
                        <span
                          className={`tower-status ${tower.status.toLowerCase()}`}
                        >
                          <span className="status-dot" />

                          {tower.status}
                        </span>
                      </td>

                      <td>
                        {tower.latitude.toFixed(4)}
                      </td>

                      <td>
                        {tower.longitude.toFixed(4)}
                      </td>

                      <td>
                        <div className="tower-row-actions">
                          <button
                            className="infra-button"
                            title="View tower details"
                            aria-label={`View ${tower.name}`}
                            onClick={() => {
                              setNotice("");

                              setRecord({
                                mode: "details",
                                tower,
                              });
                            }}
                          >
                            <Eye size={16} />
                          </button>

                          {canWrite && (
                            <button
                              className="infra-button"
                              title="Edit tower"
                              aria-label={`Edit ${tower.name}`}
                              onClick={() =>
                                openEditor(tower)
                              }
                            >
                              <Pencil size={16} />
                            </button>
                          )}

                          {canDelete && (
                            <button
                              className="infra-button danger"
                              title="Delete tower"
                              aria-label={`Delete ${tower.name}`}
                              onClick={() => {
                                setNotice("");

                                setRecord({
                                  mode: "delete",
                                  tower,
                                });
                              }}
                            >
                              <Trash2 size={16} />
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}

                  {state.data.items.length === 0 && (
                    <tr>
                      <td colSpan={7}>
                        <div className="infra-state">
                          <Search size={24} />

                          <strong>
                            No towers found
                          </strong>

                          <p>
                            Try changing the search or
                            filters.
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

            <div className="infra-pagination">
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
                of {state.data.totalCount} towers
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
                  <option value={5}>
                    5 rows
                  </option>

                  <option value={10}>
                    10 rows
                  </option>

                  <option value={20}>
                    20 rows
                  </option>

                  <option value={50}>
                    50 rows
                  </option>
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

      {editor && canWrite && (
        <TowerFormDialog
          key={
            editor.mode === "edit"
              ? editor.tower.id
              : "create"
          }
          tower={
            editor.mode === "edit"
              ? editor.tower
              : null
          }
          regions={regions}
          onClose={() => setEditor(null)}
          onSaved={handleTowerSaved}
        />
      )}

      {record &&
        (record.mode === "details" || canDelete) && (
          <TowerRecordDialog
            key={`${record.mode}-${record.tower.id}`}
            mode={record.mode}
            tower={record.tower}
            onClose={() => setRecord(null)}
            onEdit={() =>
              openEditor(record.tower)
            }
            onRequestDelete={() => {
              if (!canDelete) {
                return;
              }

              setRecord({
                mode: "delete",
                tower: record.tower,
              });
            }}
            onDeleted={handleTowerDeleted}
          />
        )}
    </section>
  );
}