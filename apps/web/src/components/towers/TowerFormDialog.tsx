import { useEffect, useRef, useState } from "react";
import { RadioTower, X } from "lucide-react";

import {
  createCellTower,
  updateCellTower,
} from "../../services/cellTowerService";

import type {
  CellTower,
  CellTowerStatus,
  CreateCellTowerRequest,
} from "../../types/cellTower";

import "../../styles/tower-form.css";

interface TowerFormDialogProps {
  tower: CellTower | null;
  regions: readonly string[];
  onClose: () => void;
  onSaved: (tower: CellTower) => void;
}

interface FormValues {
  towerCode: string;
  name: string;
  region: string;
  latitude: string;
  longitude: string;
  technology: string;
  status: CellTowerStatus;
}

export default function TowerFormDialog({
  tower,
  regions,
  onClose,
  onSaved,
}: TowerFormDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [values, setValues] = useState<FormValues>({
    towerCode: tower?.towerCode ?? "",
    name: tower?.name ?? "",
    region: tower?.region ?? "Western",
    latitude: tower ? String(tower.latitude) : "",
    longitude: tower ? String(tower.longitude) : "",
    technology: tower?.technology ?? "4G/5G",
    status: tower?.status ?? "Unknown",
  });

  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  const isEditing = tower !== null;

  const availableRegions =
    tower && !regions.includes(tower.region)
      ? [...regions, tower.region]
      : regions;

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

  function updateField<K extends keyof FormValues>(
    field: K,
    value: FormValues[K],
  ) {
    setValues((current) => ({
      ...current,
      [field]: value,
    }));
  }

  async function submitForm() {
    if (saving) return;

    setError("");

    const towerCode = values.towerCode.trim().toUpperCase();
    const latitude = Number(values.latitude);
    const longitude = Number(values.longitude);

    if (!/^[A-Z0-9-]+$/.test(towerCode)) {
      setError(
        "Tower code must contain letters, numbers or hyphens only.",
      );
      return;
    }

    if (!values.name.trim() || !values.technology.trim()) {
      setError("Name and technology are required.");
      return;
    }

    if (
      !values.latitude.trim() ||
      !Number.isFinite(latitude) ||
      latitude < -90 ||
      latitude > 90
    ) {
      setError("Latitude must be between -90 and 90.");
      return;
    }

    if (
      !values.longitude.trim() ||
      !Number.isFinite(longitude) ||
      longitude < -180 ||
      longitude > 180
    ) {
      setError("Longitude must be between -180 and 180.");
      return;
    }

    const request: CreateCellTowerRequest = {
      towerCode,
      name: values.name.trim(),
      region: values.region,
      latitude,
      longitude,
      technology: values.technology.trim(),
      status: values.status,
    };

    setSaving(true);

    try {
      const savedTower = tower
        ? await updateCellTower(tower.id, request)
        : await createCellTower(request);

      onSaved(savedTower);
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to save tower.",
      );

      setSaving(false);
    }
  }

  return (
    <dialog
      className="tower-dialog"
      ref={dialogRef}
      aria-labelledby="tower-dialog-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!saving) {
          onClose();
        }
      }}
    >
      <header className="tower-dialog-header">
        <div className="tower-dialog-icon">
          <RadioTower size={24} />
        </div>

        <div>
          <h2 id="tower-dialog-title">
            {isEditing ? "Edit Cell Tower" : "Add Cell Tower"}
          </h2>

          <p>
            {isEditing
              ? "Update infrastructure information."
              : "Register a new simulated cell site."}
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
          void submitForm();
        }}
      >
        <fieldset
          className="tower-form-grid"
          disabled={saving}
        >
          <div className="tower-form-field">
            <label htmlFor="form-towerCode">Tower Code</label>
            <input
              id="form-towerCode"
              value={values.towerCode}
              placeholder="TWR-SIM-CMB-002"
              required
              maxLength={50}
              onChange={(event) =>
                updateField("towerCode", event.target.value)
              }
            />
          </div>

          <div className="tower-form-field">
            <label htmlFor="form-name">Tower Name</label>
            <input
              id="form-name"
              value={values.name}
              placeholder="Simulated Colombo Tower"
              required
              maxLength={150}
              onChange={(event) =>
                updateField("name", event.target.value)
              }
            />
          </div>

          <div className="tower-form-field">
            <label htmlFor="form-region">Region</label>

            <select
              id="form-region"
              value={values.region}
              onChange={(event) =>
                updateField("region", event.target.value)
              }
            >
              {availableRegions.map((region) => (
                <option key={region} value={region}>
                  {region}
                </option>
              ))}
            </select>
          </div>

          <div className="tower-form-field">
            <label htmlFor="form-technology">Technology</label>
            <input
              id="form-technology"
              value={values.technology}
              required
              maxLength={50}
              onChange={(event) =>
                updateField("technology", event.target.value)
              }
            />
          </div>

          <div className="tower-form-field">
            <label htmlFor="form-latitude">Latitude</label>
            <input
              id="form-latitude"
              type="number"
              min={-90}
              max={90}
              step={0.000001}
              required
              placeholder="6.934400"
              value={values.latitude}
              onChange={(event) =>
                updateField("latitude", event.target.value)
              }
            />
          </div>

          <div className="tower-form-field">
            <label htmlFor="form-longitude">Longitude</label>
            <input
              id="form-longitude"
              type="number"
              min={-180}
              max={180}
              step={0.000001}
              required
              placeholder="79.842800"
              value={values.longitude}
              onChange={(event) =>
                updateField("longitude", event.target.value)
              }
            />
          </div>

          <div className="tower-form-field">
            <label htmlFor="form-status">Network Status</label>

            <select
              id="form-status"
              value={values.status}
              onChange={(event) =>
                updateField(
                  "status",
                  event.target.value as CellTowerStatus,
                )
              }
            >
              <option value="Operational">Operational</option>
              <option value="Degraded">Degraded</option>
              <option value="Offline">Offline</option>
              <option value="Unknown">Unknown</option>
            </select>
          </div>
        </fieldset>

        {error && (
          <div className="tower-form-error" role="alert">
            {error}
          </div>
        )}

        <footer className="tower-dialog-footer">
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
              ? "Saving..."
              : isEditing
                ? "Save Changes"
                : "Create Tower"}
          </button>
        </footer>
      </form>
    </dialog>
  );
}