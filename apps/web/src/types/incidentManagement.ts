export type IncidentSeverity =
  | "Critical"
  | "High"
  | "Medium"
  | "Low";

export type IncidentStatus =
  | "Open"
  | "Acknowledged"
  | "Investigating"
  | "Resolved"
  | "Closed";

export type WorkOrderPriority =
  | "Critical"
  | "High"
  | "Medium"
  | "Low";

export type WorkOrderStatus =
  | "Open"
  | "Assigned"
  | "InProgress"
  | "Completed"
  | "Closed"
  | "Cancelled";

export interface IncidentStatusHistory {
  id: string;
  fromStatus: IncidentStatus | null;
  toStatus: IncidentStatus;
  changedByUserId: string;
  changedAtUtc: string;
  note: string | null;
}

export interface Incident {
  id: string;
  towerId: string;
  towerCode: string;
  towerName: string;
  region: string;
  title: string;
  description: string;
  severity: IncidentSeverity;
  status: IncidentStatus;
  source: string;
  isSimulated: boolean;
  openedAtUtc: string;
  acknowledgedAtUtc: string | null;
  investigatingAtUtc: string | null;
  resolvedAtUtc: string | null;
  closedAtUtc: string | null;
  lastTelemetryAtUtc: string | null;
  mttrMinutes: number | null;
  updatedAtUtc: string;
}

export interface IncidentDetail {
  incident: Incident;
  statusHistory: IncidentStatusHistory[];
  workOrders: WorkOrder[];
}

export interface IncidentPage {
  items: Incident[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface AssignableEngineer {
  id: string;
  displayName: string;
}

export interface WorkOrderStatusHistory {
  id: string;
  fromStatus: WorkOrderStatus | null;
  toStatus: WorkOrderStatus;
  changedByUserId: string;
  changedAtUtc: string;
  note: string | null;
}

export interface WorkOrderNote {
  id: string;
  authorUserId: string;
  authorDisplayName: string;
  note: string;
  createdAtUtc: string;
}

export interface WorkOrder {
  id: string;
  incidentId: string;
  towerId: string;
  towerCode: string;
  towerName: string;
  title: string;
  description: string;
  priority: WorkOrderPriority;
  status: WorkOrderStatus;
  assignedEngineerId: string | null;
  assignedEngineerName: string | null;
  dueAtUtc: string | null;
  createdAtUtc: string;
  assignedAtUtc: string | null;
  startedAtUtc: string | null;
  completedAtUtc: string | null;
  closedAtUtc: string | null;
  updatedAtUtc: string;
}

export interface WorkOrderDetail {
  workOrder: WorkOrder;
  statusHistory: WorkOrderStatusHistory[];
  notes: WorkOrderNote[];
}

export interface WorkOrderPage {
  items: WorkOrder[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface IncidentDashboardSummary {
  activeIncidentCount: number;
  criticalIncidentCount: number;
  highIncidentCount: number;
  pendingWorkOrderCount: number;
  averageMttrMinutes: number;
  lastGeneratedAtUtc: string | null;
  isSimulated: boolean;
}

export interface WorkOrderDashboardSummary {
  openCount: number;
  assignedCount: number;
  inProgressCount: number;
  completedCount: number;
  overdueCount: number;
  isSimulated: boolean;
}

export interface CreateIncidentRequest {
  towerId: string;
  title: string;
  description: string;
  severity: IncidentSeverity;
}

export interface TransitionIncidentRequest {
  status: IncidentStatus;
  note?: string;
}

export interface CreateWorkOrderRequest {
  incidentId: string;
  title: string;
  description: string;
  priority: WorkOrderPriority;
  assignedEngineerId?: string;
  dueAtUtc?: string;
}

export interface AssignWorkOrderRequest {
  assignedEngineerId: string;
  note?: string;
}

export interface TransitionWorkOrderRequest {
  status: WorkOrderStatus;
  note?: string;
}

export interface CreateWorkOrderNoteRequest {
  note: string;
}
