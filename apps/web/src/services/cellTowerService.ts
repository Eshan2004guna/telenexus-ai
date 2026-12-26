import type {
  CellTower,
  CellTowerStatus,
  PagedResult,
  CreateCellTowerRequest,
} from "../types/cellTower";

import { authenticatedFetch } from "./authSession";

export interface CellTowerFilters {
  search?: string;
  region?: string;
  status?: CellTowerStatus | "";
}

export async function getCellTowers(
  page = 1,
  pageSize = 20,
  signal?: AbortSignal,
  filters: CellTowerFilters = {},
): Promise<PagedResult<CellTower>> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (filters.search?.trim()) {
    params.set("search", filters.search.trim());
  }

  if (filters.region) {
    params.set("region", filters.region);
  }

  if (filters.status) {
    params.set("status", filters.status);
  }

  const response = await authenticatedFetch(`/api/towers?${params}`, {
    signal,
  });

  if (!response.ok) {
    throw new Error(
      `Unable to load cell towers. HTTP ${response.status}`,
    );
  }

  return response.json();
}

export async function getAllCellTowers(
  signal?: AbortSignal,
): Promise<CellTower[]> {
  const firstPage = await getCellTowers(1, 100, signal);

  const towers = [...firstPage.items];

  for (let page = 2; page <= firstPage.totalPages; page++) {
    const result = await getCellTowers(page, 100, signal);

    towers.push(...result.items);
  }

  return towers;
}
async function saveCellTower(
  request: CreateCellTowerRequest,
  id?: string,
): Promise<CellTower> {
  const response = await authenticatedFetch(
    id ? `/api/towers/${encodeURIComponent(id)}` : "/api/towers",
    {
      method: id ? "PUT" : "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify(request),
    },
  );

  if (response.status === 409) {
    throw new Error("This tower code already exists.");
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as {
      title?: string;
      detail?: string;
      errors?: Record<string, string[]>;
    } | null;

    const validationErrors = Object.values(
      problem?.errors ?? {},
    )
      .flat()
      .join(" ");

    throw new Error(
      validationErrors ||
        problem?.detail ||
        problem?.title ||
        `Unable to save tower. HTTP ${response.status}`,
    );
  }

  return response.json();
}

export function createCellTower(
  request: CreateCellTowerRequest,
): Promise<CellTower> {
  return saveCellTower(request);
}

export function updateCellTower(
  id: string,
  request: CreateCellTowerRequest,
): Promise<CellTower> {
  return saveCellTower(request, id);
}
export async function deleteCellTower(id: string): Promise<void> {
  const response = await authenticatedFetch(
    `/api/towers/${encodeURIComponent(id)}`,
    {
      method: "DELETE",
    },
  );

  if (response.status === 404) {
    throw new Error("Cell tower was not found.");
  }

  if (!response.ok) {
    throw new Error(
      `Unable to delete cell tower. HTTP ${response.status}`,
    );
  }
}