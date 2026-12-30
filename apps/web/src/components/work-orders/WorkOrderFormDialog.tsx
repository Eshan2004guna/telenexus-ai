import {
  useEffect,
  useRef,
  useState,
} from "react";

import {
  ClipboardList,
  X,
} from "lucide-react";

import {
  createWorkOrder,
} from "../../services/incidentService";

import type {
  AssignableEngineer,
  Incident,
  WorkOrder,
  WorkOrderPriority,
} from "../../types/incidentManagement";

interface WorkOrderFormDialogProps {
  incidents: Incident[];
  engineers: AssignableEngineer[];
  incidentId?: string;
  onClose: () => void;
  onSaved: (workOrder: WorkOrder) => void;
}

export default function WorkOrderFormDialog({
  incidents,
  engineers,
  incidentId,
  onClose,
  onSaved,
}: WorkOrderFormDialogProps) {
  const dialogRef =
    useRef<HTMLDialogElement>(null);

  const [selectedIncidentId, setSelectedIncidentId] =
    useState(incidentId ?? "");

  const [title, setTitle] = useState("");
  const [description, setDescription] =
    useState("");

  const [priority, setPriority] =
    useState<WorkOrderPriority>("Medium");

  const [assignedEngineerId, setAssignedEngineerId] =
    useState("");

  const [dueDate, setDueDate] = useState("");
  const [saving, setSaving] =
    useState(false);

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

  async function submit() {
    if (saving) {
      return;
    }

    setError("");

    if (!selectedIncidentId) {
      setError("Select an incident.");
      return;
    }

    if (
      title.trim().length < 3 ||
      description.trim().length < 3
    ) {
      setError(
        "Title and description must be at least 3 characters.",
      );
      return;
    }

    let dueAtUtc: string | undefined;

    if (dueDate) {
      const due = new Date(dueDate);

      if (
        !Number.isFinite(due.getTime()) ||
        due.getTime() <= Date.now()
      ) {
        setError(
          "Due date must be in the future.",
        );
        return;
      }

      dueAtUtc = due.toISOString();
    }

    setSaving(true);

    try {
      const workOrder = await createWorkOrder({
        incidentId:
          selectedIncidentId,
        title: title.trim(),
        description:
          description.trim(),
        priority,
        assignedEngineerId:
          assignedEngineerId ||
          undefined,
        dueAtUtc,
      });

      onSaved(workOrder);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to create work order.",
      );

      setSaving(false);
    }
  }

  return (
    <dialog
      className="incident-dialog"
      ref={dialogRef}
      aria-labelledby="work-order-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!saving) {
          onClose();
        }
      }}
    >
      <header className="incident-dialog-header">
        <div className="incident-dialog-icon">
          <ClipboardList size={24} />
        </div>

        <div>
          <h2 id="work-order-dialog-title">
            Create Work Order
          </h2>

          <p>
            Assign operational remediation work.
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
          void submit();
        }}
      >
        <fieldset
          className="incident-form-grid"
          disabled={saving}
        >
          <div className="incident-form-field full-width">
            <label htmlFor="work-order-incident">
              Incident
            </label>

            <select
              id="work-order-incident"
              value={selectedIncidentId}
              required
              disabled={Boolean(incidentId)}
              onChange={(event) =>
                setSelectedIncidentId(
                  event.target.value,
                )
              }
            >
              <option value="">
                Select incident
              </option>

              {incidents.map((incident) => (
                <option
                  key={incident.id}
                  value={incident.id}
                >
                  {incident.title} ·{" "}
                  {incident.severity}
                </option>
              ))}
            </select>
          </div>

          <div className="incident-form-field full-width">
            <label htmlFor="work-order-title">
              Title
            </label>

            <input
              id="work-order-title"
              value={title}
              maxLength={150}
              required
              onChange={(event) =>
                setTitle(
                  event.target.value,
                )
              }
            />
          </div>

          <div className="incident-form-field full-width">
            <label htmlFor="work-order-description">
              Description
            </label>

            <textarea
              id="work-order-description"
              value={description}
              maxLength={2000}
              required
              rows={5}
              onChange={(event) =>
                setDescription(
                  event.target.value,
                )
              }
            />
          </div>

          <div className="incident-form-field">
            <label htmlFor="work-order-priority">
              Priority
            </label>

            <select
              id="work-order-priority"
              value={priority}
              onChange={(event) =>
                setPriority(
                  event.target
                    .value as WorkOrderPriority,
                )
              }
            >
              <option value="Critical">
                Critical
              </option>

              <option value="High">
                High
              </option>

              <option value="Medium">
                Medium
              </option>

              <option value="Low">
                Low
              </option>
            </select>
          </div>

          <div className="incident-form-field">
            <label htmlFor="work-order-engineer">
              Assigned engineer
            </label>

            <select
              id="work-order-engineer"
              value={assignedEngineerId}
              onChange={(event) =>
                setAssignedEngineerId(
                  event.target.value,
                )
              }
            >
              <option value="">
                Assign later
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
          </div>

          <div className="incident-form-field full-width">
            <label htmlFor="work-order-due">
              Due date
            </label>

            <input
              id="work-order-due"
              type="datetime-local"
              value={dueDate}
              onChange={(event) =>
                setDueDate(
                  event.target.value,
                )
              }
            />
          </div>
        </fieldset>

        {error && (
          <div
            className="incident-form-error"
            role="alert"
          >
            {error}
          </div>
        )}

        <footer className="incident-dialog-footer">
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
              ? "Creating..."
              : "Create Work Order"}
          </button>
        </footer>
      </form>
    </dialog>
  );
}
