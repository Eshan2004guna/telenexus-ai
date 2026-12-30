import {
  useEffect,
  useRef,
  useState,
} from "react";

import {
  TriangleAlert,
  X,
} from "lucide-react";

import { createIncident } from "../../services/incidentService";

import type {
  CellTower,
} from "../../types/cellTower";

import type {
  Incident,
  IncidentSeverity,
} from "../../types/incidentManagement";

interface IncidentFormDialogProps {
  towers: CellTower[];
  onClose: () => void;
  onSaved: (incident: Incident) => void;
}

export default function IncidentFormDialog({
  towers,
  onClose,
  onSaved,
}: IncidentFormDialogProps) {
  const dialogRef =
    useRef<HTMLDialogElement>(null);

  const [towerId, setTowerId] =
    useState(towers[0]?.id ?? "");

  const [title, setTitle] = useState("");
  const [description, setDescription] =
    useState("");

  const [severity, setSeverity] =
    useState<IncidentSeverity>("Medium");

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

    if (!towerId) {
      setError("Select a cell tower.");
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

    setSaving(true);

    try {
      const incident = await createIncident({
        towerId,
        title: title.trim(),
        description:
          description.trim(),
        severity,
      });

      onSaved(incident);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to create incident.",
      );

      setSaving(false);
    }
  }

  return (
    <dialog
      className="incident-dialog"
      ref={dialogRef}
      aria-labelledby="incident-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!saving) {
          onClose();
        }
      }}
    >
      <header className="incident-dialog-header">
        <div className="incident-dialog-icon">
          <TriangleAlert size={24} />
        </div>

        <div>
          <h2 id="incident-dialog-title">
            Create Incident
          </h2>

          <p>
            Record a manually verified network incident.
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
            <label htmlFor="incident-tower">
              Cell tower
            </label>

            <select
              id="incident-tower"
              value={towerId}
              required
              onChange={(event) =>
                setTowerId(
                  event.target.value,
                )
              }
            >
              <option value="">
                Select tower
              </option>

              {towers.map((tower) => (
                <option
                  key={tower.id}
                  value={tower.id}
                >
                  {tower.name} ·{" "}
                  {tower.towerCode}
                </option>
              ))}
            </select>
          </div>

          <div className="incident-form-field full-width">
            <label htmlFor="incident-title">
              Title
            </label>

            <input
              id="incident-title"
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
            <label htmlFor="incident-description">
              Description
            </label>

            <textarea
              id="incident-description"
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

          <div className="incident-form-field full-width">
            <label htmlFor="incident-severity">
              Severity
            </label>

            <select
              id="incident-severity"
              value={severity}
              onChange={(event) =>
                setSeverity(
                  event.target
                    .value as IncidentSeverity,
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
              : "Create Incident"}
          </button>
        </footer>
      </form>
    </dialog>
  );
}
