import { useEffect, useRef, useState } from "react";

import {
  RadioTower,
  X,
  Pencil,
  Trash2,
  TriangleAlert,
} from "lucide-react";

import { useTowerPermissions } from "../../auth/useTowerPermissions";

import { deleteCellTower } from "../../services/cellTowerService";

import type { CellTower } from "../../types/cellTower";

import "../../styles/tower-form.css";

interface TowerRecordDialogProps {
  tower: CellTower;
  mode: "details" | "delete";
  onClose: () => void;
  onEdit: () => void;
  onRequestDelete: () => void;
  onDeleted: () => void;
}

export default function TowerRecordDialog({
  tower,
  mode,
  onClose,
  onEdit,
  onRequestDelete,
  onDeleted,
}: TowerRecordDialogProps) {
  const { canWrite, canDelete } =
    useTowerPermissions();

  const dialogRef =
    useRef<HTMLDialogElement>(null);

  const [deleting, setDeleting] =
    useState(false);

  const [error, setError] =
    useState("");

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

  async function confirmDelete() {
    if (deleting || !canDelete) {
      return;
    }

    setDeleting(true);
    setError("");

    try {
      await deleteCellTower(tower.id);

      onDeleted();
    } catch (requestError) {
      setError(
        requestError instanceof Error
          ? requestError.message
          : "Unable to delete tower.",
      );

      setDeleting(false);
    }
  }

  const createdAt = new Date(
    tower.createdAt,
  ).toLocaleString("en-GB", {
    timeZone: "Asia/Colombo",
  });

  return (
    <dialog
      ref={dialogRef}
      className="tower-dialog"
      aria-labelledby="tower-record-title"
      onCancel={(event) => {
        event.preventDefault();

        if (!deleting) {
          onClose();
        }
      }}
    >
      <header className="tower-dialog-header">
        <div
          className={
            mode === "delete"
              ? "tower-dialog-icon danger"
              : "tower-dialog-icon"
          }
        >
          {mode === "delete" ? (
            <TriangleAlert size={24} />
          ) : (
            <RadioTower size={24} />
          )}
        </div>

        <div>
          <h2 id="tower-record-title">
            {mode === "delete"
              ? "Delete Cell Tower"
              : "Cell Tower Details"}
          </h2>

          <p>{tower.towerCode}</p>
        </div>

        <button
          className="icon-button dialog-close"
          onClick={onClose}
          disabled={deleting}
          aria-label="Close dialog"
        >
          <X size={21} />
        </button>
      </header>

      {mode === "details" ? (
        <>
          <div className="tower-details-body">
            <div className="tower-details-heading">
              <h3>{tower.name}</h3>

              <span
                className={`tower-status ${tower.status.toLowerCase()}`}
              >
                <span className="status-dot" />

                {tower.status}
              </span>
            </div>

            <dl className="tower-details-grid">
              <div className="tower-detail-item">
                <dt>Tower Code</dt>

                <dd>{tower.towerCode}</dd>
              </div>

              <div className="tower-detail-item">
                <dt>Region</dt>

                <dd>{tower.region}</dd>
              </div>

              <div className="tower-detail-item">
                <dt>Technology</dt>

                <dd>{tower.technology}</dd>
              </div>

              <div className="tower-detail-item">
                <dt>Status</dt>

                <dd>{tower.status}</dd>
              </div>

              <div className="tower-detail-item">
                <dt>Latitude</dt>

                <dd>
                  {tower.latitude.toFixed(6)}
                </dd>
              </div>

              <div className="tower-detail-item">
                <dt>Longitude</dt>

                <dd>
                  {tower.longitude.toFixed(6)}
                </dd>
              </div>

              <div className="tower-detail-item">
                <dt>Registered At (SLST)</dt>

                <dd>{createdAt}</dd>
              </div>

              <div className="tower-detail-item">
                <dt>Environment</dt>

                <dd>Simulation</dd>
              </div>

              <div className="tower-detail-item full-width">
                <dt>Record ID</dt>

                <dd>{tower.id}</dd>
              </div>
            </dl>
          </div>

          <footer className="tower-dialog-footer">
            {canDelete && (
              <button
                className="infra-button danger"
                onClick={onRequestDelete}
              >
                <Trash2 size={16} />
                Delete
              </button>
            )}

            <button
              className="infra-button"
              onClick={onClose}
            >
              Close
            </button>

            {canWrite && (
              <button
                className="infra-button primary"
                onClick={onEdit}
              >
                <Pencil size={16} />
                Edit Tower
              </button>
            )}
          </footer>
        </>
      ) : (
        <>
          <div className="tower-delete-body">
            <p>
              Are you sure you want to permanently
              delete this cell tower?
            </p>

            <div className="tower-delete-record">
              <RadioTower size={22} />

              <div>
                <strong>{tower.name}</strong>

                <span>{tower.towerCode}</span>
              </div>
            </div>

            <p className="tower-delete-warning">
              This action cannot be undone.
            </p>
          </div>

          {!canDelete && (
            <div
              className="tower-form-error"
              role="alert"
            >
              You do not have permission to delete
              cell towers.
            </div>
          )}

          {error && (
            <div
              className="tower-form-error"
              role="alert"
            >
              {error}
            </div>
          )}

          <footer className="tower-dialog-footer">
            <button
              className="infra-button"
              onClick={onClose}
              disabled={deleting}
              autoFocus
            >
              Cancel
            </button>

            <button
              className="infra-button danger-solid"
              disabled={deleting || !canDelete}
              onClick={() =>
                void confirmDelete()
              }
            >
              <Trash2 size={16} />

              {deleting
                ? "Deleting..."
                : "Delete Tower"}
            </button>
          </footer>
        </>
      )}
    </dialog>
  );
}