import {
  useEffect,
  useRef,
  useState,
} from "react";

import {
  ClipboardList,
  Clock3,
  TriangleAlert,
  X,
} from "lucide-react";

import {
  acknowledgeIncident,
  transitionIncident,
} from "../../services/incidentService";

import type {
  IncidentDetail,
  IncidentStatus,
} from "../../types/incidentManagement";

interface IncidentDetailsDialogProps {
  detail: IncidentDetail;
  canMutate: boolean;
  canCreateWorkOrder: boolean;
  onClose: () => void;
  onUpdated: () => void;
  onCreateWorkOrder: (
    incidentId: string,
  ) => void;
}

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function IncidentDetailsDialog({
  detail,
  canMutate,
  canCreateWorkOrder,
  onClose,
  onUpdated,
  onCreateWorkOrder,
}: IncidentDetailsDialogProps) {
  const dialogRef =
    useRef<HTMLDialogElement>(null);

  const [busy, setBusy] = useState(false);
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

  const incident = detail.incident;

  const nextStatus =
    incident.status === "Open"
      ? "Acknowledged"
      : incident.status === "Acknowledged"
        ? "Investigating"
        : incident.status === "Investigating"
          ? "Resolved"
          : incident.status === "Resolved"
            ? "Closed"
            : null;

  async function changeStatus(
    status: IncidentStatus,
  ) {
    if (busy) {
      return;
    }

    setBusy(true);
    setError("");

    try {
      const updated =
        status === "Acknowledged"
          ? await acknowledgeIncident(
              incident.id,
            )
          : await transitionIncident(
              incident.id,
              {
                status,
              },
            );

      void updated;
      onUpdated();
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to update incident.",
      );

      setBusy(false);
    }
  }

  return (
    <dialog
      className="incident-dialog details"
      ref={dialogRef}
      aria-labelledby="incident-details-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!busy) {
          onClose();
        }
      }}
    >
      <header className="incident-dialog-header">
        <div className="incident-dialog-icon">
          <TriangleAlert size={24} />
        </div>

        <div>
          <h2 id="incident-details-title">
            {incident.title}
          </h2>

          <p>
            {incident.towerName} ·{" "}
            {incident.towerCode}
          </p>
        </div>

        <button
          type="button"
          className="icon-button dialog-close"
          disabled={busy}
          onClick={onClose}
          aria-label="Close dialog"
        >
          <X size={21} />
        </button>
      </header>

      <div className="incident-details-body">
        <div className="incident-detail-badges">
          <span
            className={`severity-badge ${incident.severity.toLowerCase()}`}
          >
            {incident.severity}
          </span>

          <span
            className={`status-badge ${incident.status.toLowerCase()}`}
          >
            {incident.status}
          </span>

          {incident.isSimulated && (
            <span className="simulation-badge">
              Simulated
            </span>
          )}
        </div>

        <p className="incident-description">
          {incident.description}
        </p>

        <dl className="incident-detail-grid">
          <div>
            <dt>Region</dt>
            <dd>{incident.region}</dd>
          </div>

          <div>
            <dt>Opened</dt>
            <dd>
              {formatDate(
                incident.openedAtUtc,
              )}
            </dd>
          </div>

          <div>
            <dt>Last telemetry</dt>
            <dd>
              {incident.lastTelemetryAtUtc
                ? formatDate(
                    incident.lastTelemetryAtUtc,
                  )
                : "N/A"}
            </dd>
          </div>

          <div>
            <dt>MTTR</dt>
            <dd>
              {incident.mttrMinutes === null
                ? "N/A"
                : `${incident.mttrMinutes.toFixed(
                    2,
                  )} min`}
            </dd>
          </div>
        </dl>

        {canMutate && nextStatus && (
          <button
            type="button"
            className="infra-button primary"
            disabled={busy}
            onClick={() =>
              void changeStatus(nextStatus)
            }
          >
            {nextStatus === "Acknowledged"
              ? "Acknowledge"
              : `Move to ${nextStatus}`}
          </button>
        )}

        {canCreateWorkOrder && (
          <button
            type="button"
            className="infra-button"
            disabled={busy}
            onClick={() =>
              onCreateWorkOrder(
                incident.id,
              )
            }
          >
            <ClipboardList size={16} />
            Create Work Order
          </button>
        )}

        {error && (
          <div
            className="incident-form-error"
            role="alert"
          >
            {error}
          </div>
        )}

        <section className="incident-timeline">
          <h3>
            <Clock3 size={18} />
            Status History
          </h3>

          {detail.statusHistory.map(
            (history) => (
              <div
                key={history.id}
                className="incident-timeline-row"
              >
                <span />
                <div>
                  <strong>
                    {history.toStatus}
                  </strong>

                  <small>
                    {formatDate(
                      history.changedAtUtc,
                    )}
                  </small>

                  {history.note && (
                    <p>{history.note}</p>
                  )}
                </div>
              </div>
            ),
          )}
        </section>

        <section className="incident-work-orders">
          <h3>Associated Work Orders</h3>

          {detail.workOrders.map(
            (workOrder) => (
              <div
                key={workOrder.id}
                className="incident-work-order-row"
              >
                <div>
                  <strong>
                    {workOrder.title}
                  </strong>

                  <small>
                    {workOrder.priority} ·{" "}
                    {workOrder.status}
                  </small>
                </div>

                {workOrder.assignedEngineerName && (
                  <span>
                    {
                      workOrder
                        .assignedEngineerName
                    }
                  </span>
                )}
              </div>
            ),
          )}

          {detail.workOrders.length === 0 && (
            <p>No work orders created.</p>
          )}
        </section>
      </div>
    </dialog>
  );
}
