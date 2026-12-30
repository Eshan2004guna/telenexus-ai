import {
  useEffect,
  useRef,
  useState,
} from "react";

import {
  ClipboardList,
  Clock3,
  X,
} from "lucide-react";

import {
  addWorkOrderNote,
  assignWorkOrder,
  transitionWorkOrder,
} from "../../services/incidentService";

import type {
  AssignableEngineer,
  WorkOrderDetail,
  WorkOrderStatus,
} from "../../types/incidentManagement";

interface WorkOrderDetailsDialogProps {
  detail: WorkOrderDetail;
  engineers: AssignableEngineer[];
  currentUserId: string;
  canManage: boolean;
  canUpdate: boolean;
  onClose: () => void;
  onUpdated: () => void;
}

function formatDate(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export default function WorkOrderDetailsDialog({
  detail,
  engineers,
  currentUserId,
  canManage,
  canUpdate,
  onClose,
  onUpdated,
}: WorkOrderDetailsDialogProps) {
  const dialogRef =
    useRef<HTMLDialogElement>(null);

  const [assignedEngineerId, setAssignedEngineerId] =
    useState(
      detail.workOrder.assignedEngineerId ??
        "",
    );

  const [note, setNote] = useState("");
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

  const workOrder = detail.workOrder;

  const isAssignedEngineer =
    workOrder.assignedEngineerId ===
    currentUserId;

  const canChangeStatus =
    canManage ||
    (canUpdate && isAssignedEngineer);

  const nextStatus =
    workOrder.status === "Open"
      ? "Assigned"
      : workOrder.status === "Assigned"
        ? "InProgress"
        : workOrder.status === "InProgress"
          ? "Completed"
          : workOrder.status === "Completed"
            ? "Closed"
            : null;

  async function saveAssignment() {
    if (
      busy ||
      !assignedEngineerId
    ) {
      return;
    }

    setBusy(true);
    setError("");

    try {
      await assignWorkOrder(
        workOrder.id,
        {
          assignedEngineerId,
          note:
            note.trim() || undefined,
        },
      );

      setNote("");
      onUpdated();
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to assign work order.",
      );

      setBusy(false);
    }
  }

  async function changeStatus(
    status: WorkOrderStatus,
  ) {
    if (busy) {
      return;
    }

    setBusy(true);
    setError("");

    try {
      await transitionWorkOrder(
        workOrder.id,
        {
          status,
          note:
            note.trim() || undefined,
        },
      );

      setNote("");
      onUpdated();
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to update work order.",
      );

      setBusy(false);
    }
  }

  async function saveNote() {
    if (
      busy ||
      !note.trim()
    ) {
      return;
    }

    setBusy(true);
    setError("");

    try {
      await addWorkOrderNote(
        workOrder.id,
        {
          note: note.trim(),
        },
      );

      setNote("");
      onUpdated();
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to add note.",
      );

      setBusy(false);
    }
  }

  return (
    <dialog
      className="incident-dialog details"
      ref={dialogRef}
      aria-labelledby="work-order-details-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!busy) {
          onClose();
        }
      }}
    >
      <header className="incident-dialog-header">
        <div className="incident-dialog-icon">
          <ClipboardList size={24} />
        </div>

        <div>
          <h2 id="work-order-details-title">
            {workOrder.title}
          </h2>

          <p>
            {workOrder.towerName} ·{" "}
            {workOrder.towerCode}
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
            className={`priority-badge ${workOrder.priority.toLowerCase()}`}
          >
            {workOrder.priority}
          </span>

          <span
            className={`status-badge ${workOrder.status.toLowerCase()}`}
          >
            {workOrder.status}
          </span>
        </div>

        <p className="incident-description">
          {workOrder.description}
        </p>

        <dl className="incident-detail-grid">
          <div>
            <dt>Assigned engineer</dt>
            <dd>
              {workOrder.assignedEngineerName ??
                "Unassigned"}
            </dd>
          </div>

          <div>
            <dt>Due date</dt>
            <dd>
              {workOrder.dueAtUtc
                ? formatDate(
                    workOrder.dueAtUtc,
                  )
                : "N/A"}
            </dd>
          </div>

          <div>
            <dt>Created</dt>
            <dd>
              {formatDate(
                workOrder.createdAtUtc,
              )}
            </dd>
          </div>

          <div>
            <dt>Updated</dt>
            <dd>
              {formatDate(
                workOrder.updatedAtUtc,
              )}
            </dd>
          </div>
        </dl>

        {canManage && (
          <div className="work-order-assignment">
            <label htmlFor="work-order-assignment">
              Assigned engineer
            </label>

            <select
              id="work-order-assignment"
              value={assignedEngineerId}
              disabled={busy}
              onChange={(event) =>
                setAssignedEngineerId(
                  event.target.value,
                )
              }
            >
              <option value="">
                Select engineer
              </option>

              {engineers.map((engineer) => (
                <option
                  key={engineer.id}
                  value={engineer.id}
                >
                  {engineer.displayName}
                </option>
              ))}
            </select>

            <button
              type="button"
              className="infra-button"
              disabled={
                busy ||
                !assignedEngineerId
              }
              onClick={() =>
                void saveAssignment()
              }
            >
              Assign
            </button>
          </div>
        )}

        {canChangeStatus &&
          nextStatus &&
          nextStatus !== "Assigned" && (
            <button
              type="button"
              className="infra-button primary"
              disabled={busy}
              onClick={() =>
                void changeStatus(
                  nextStatus,
                )
              }
            >
              Move to {nextStatus}
            </button>
          )}

        {canChangeStatus &&
          workOrder.status !==
            "Completed" &&
          workOrder.status !==
            "Closed" &&
          workOrder.status !==
            "Cancelled" && (
            <button
              type="button"
              className="infra-button danger"
              disabled={busy}
              onClick={() =>
                void changeStatus(
                  "Cancelled",
                )
              }
            >
              Cancel Work Order
            </button>
          )}

        {canChangeStatus && (
          <div className="work-order-note-form">
            <label htmlFor="work-order-note">
              Operational note
            </label>

            <textarea
              id="work-order-note"
              value={note}
              maxLength={2000}
              rows={3}
              disabled={busy}
              onChange={(event) =>
                setNote(
                  event.target.value,
                )
              }
            />

            <button
              type="button"
              className="infra-button"
              disabled={
                busy ||
                !note.trim()
              }
              onClick={() =>
                void saveNote()
              }
            >
              Add Note
            </button>
          </div>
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

        <section className="work-order-notes">
          <h3>Operational Notes</h3>

          {detail.notes.map((item) => (
            <div
              key={item.id}
              className="work-order-note-row"
            >
              <strong>
                {item.authorDisplayName}
              </strong>

              <small>
                {formatDate(
                  item.createdAtUtc,
                )}
              </small>

              <p>{item.note}</p>
            </div>
          ))}

          {detail.notes.length === 0 && (
            <p>No notes added.</p>
          )}
        </section>
      </div>
    </dialog>
  );
}
