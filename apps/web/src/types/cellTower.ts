export type CellTowerStatus =
  | "Operational"
  | "Degraded"
  | "Offline"
  | "Unknown";

export interface CellTower {
  id: string;
  towerCode: string;
  name: string;
  region: string;
  latitude: number;
  longitude: number;
  technology: string;
  status: CellTowerStatus;
  createdAt: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
export interface CreateCellTowerRequest {
  towerCode: string;
  name: string;
  region: string;
  latitude: number;
  longitude: number;
  technology: string;
  status: CellTowerStatus;
}