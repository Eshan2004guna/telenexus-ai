import { authenticatedFetch } from "./authSession";

import type {
  AssignableEngineer,
  AssignWorkOrderRequest,
  CreateIncidentRequest,
  CreateWorkOrderNoteRequest,
  CreateWorkOrderRequest,
  Incident,
  IncidentDashboardSummary,
  IncidentDetail,
  IncidentPage,
  TransitionIncidentRequest,
  TransitionWorkOrderRequest,
  WorkOrder,
  WorkOrderDashboardSummary,
  WorkOrderDetail,
  WorkOrderPage,
  WorkOrderNote,
} from "../types/incidentManagement";

export interface IncidentFilters {
  search?: string;
  severity?: string;
  status?: string;
  towerId?: string;
  isSimulated?: boolean;
}

export interface WorkOrderFilters {
  search?: string;
  status?: string;
  priority?: string;
  incidentId?: string;
  assignedEngineerId?: string;
}

async function readError(
  response: Response,
  fallback: string,
): Promise<Error> {
  const problem = (await response.json().catch(() => null)) as {
    message?: string;
    detail?: string;
    title?: string;
  } | null;

  return new Error(
    problem?.message ||
      problem?.detail ||
      problem?.title ||
      fallback,
  );
}

async function getJson<T>(
  path: string,
  signal?: AbortSignal,
): Promise<T> {
  const response = await authenticatedFetch(path, {
    signal,
  });

  if (!response.ok) {
    throw await readError(
      response,
      "Unable to load incident management data.",
    );
  }

  return response.json();
}

async function sendMutation<T>(
  path: string,
  method: "POST" | "PUT",
  body?: unknown,
): Promise<T> {
  const response = await authenticatedFetch(path, {
    method,
    headers: body
      ? {
          "Content-Type": "application/json",
        }
      : undefined,
    body: body
      ? JSON.stringify(body)
      : undefined,
  });

  if (!response.ok) {
    throw await readError(
      response,
      "The incident management request failed.",
    );
  }

  return response.json();
}

export function getIncidents(
  page = 1,
  pageSize = 20,
  signal?: AbortSignal,
  filters: IncidentFilters = {},
): Promise<IncidentPage> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (filters.search?.trim()) {
    params.set(
      "search",
      filters.search.trim(),
    );
  }

  if (filters.severity) {
    params.set(
      "severity",
      filters.severity,
    );
  }

  if (filters.status) {
    params.set(
      "status",
      filters.status,
    );
  }

  if (filters.towerId) {
    params.set(
      "towerId",
      filters.towerId,
    );
  }

  if (filters.isSimulated !== undefined) {
    params.set(
      "isSimulated",
      String(filters.isSimulated),
    );
  }

  return getJson(
    `/api/incidents?${params}`,
    signal,
  );
}

export function getIncident(
  id: string,
  signal?: AbortSignal,
): Promise<IncidentDetail> {
  return getJson(
    `/api/incidents/${encodeURIComponent(id)}`,
    signal,
  );
}

export function createIncident(
  request: CreateIncidentRequest,
): Promise<Incident> {
  return sendMutation(
    "/api/incidents",
    "POST",
    request,
  );
}

export function acknowledgeIncident(
  id: string,
): Promise<Incident> {
  return sendMutation(
    `/api/incidents/${encodeURIComponent(id)}/acknowledge`,
    "POST",
  );
}

export function transitionIncident(
  id: string,
  request: TransitionIncidentRequest,
): Promise<Incident> {
  return sendMutation(
    `/api/incidents/${encodeURIComponent(id)}/status`,
    "PUT",
    request,
  );
}

export function generateIncidents(): Promise<{
  generatedIncidentCount: number;
}> {
  return sendMutation(
    "/api/incidents/generate",
    "POST",
  );
}

export function getIncidentDashboard(
  signal?: AbortSignal,
): Promise<IncidentDashboardSummary> {
  return getJson(
    "/api/incidents/dashboard",
    signal,
  );
}

export function getWorkOrders(
  page = 1,
  pageSize = 20,
  signal?: AbortSignal,
  filters: WorkOrderFilters = {},
): Promise<WorkOrderPage> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (filters.search?.trim()) {
    params.set(
      "search",
      filters.search.trim(),
    );
  }

  if (filters.status) {
    params.set(
      "status",
      filters.status,
    );
  }

  if (filters.priority) {
    params.set(
      "priority",
      filters.priority,
    );
  }

  if (filters.incidentId) {
    params.set(
      "incidentId",
      filters.incidentId,
    );
  }

  if (filters.assignedEngineerId) {
    params.set(
      "assignedEngineerId",
      filters.assignedEngineerId,
    );
  }

  return getJson(
    `/api/work-orders?${params}`,
    signal,
  );
}

export function getWorkOrder(
  id: string,
  signal?: AbortSignal,
): Promise<WorkOrderDetail> {
  return getJson(
    `/api/work-orders/${encodeURIComponent(id)}`,
    signal,
  );
}

export function createWorkOrder(
  request: CreateWorkOrderRequest,
): Promise<WorkOrder> {
  return sendMutation(
    "/api/work-orders",
    "POST",
    request,
  );
}

export function assignWorkOrder(
  id: string,
  request: AssignWorkOrderRequest,
): Promise<WorkOrder> {
  return sendMutation(
    `/api/work-orders/${encodeURIComponent(id)}/assignment`,
    "PUT",
    request,
  );
}

export function transitionWorkOrder(
  id: string,
  request: TransitionWorkOrderRequest,
): Promise<WorkOrder> {
  return sendMutation(
    `/api/work-orders/${encodeURIComponent(id)}/status`,
    "PUT",
    request,
  );
}

export function addWorkOrderNote(
  id: string,
  request: CreateWorkOrderNoteRequest,
): Promise<WorkOrderNote> {
  return sendMutation(
    `/api/work-orders/${encodeURIComponent(id)}/notes`,
    "POST",
    request,
  );
}

export function getWorkOrderDashboard(
  signal?: AbortSignal,
): Promise<WorkOrderDashboardSummary> {
  return getJson(
    "/api/work-orders/dashboard",
    signal,
  );
}

export function getNetworkEngineers(
  signal?: AbortSignal,
): Promise<AssignableEngineer[]> {
  return getJson("/api/work-orders/engineers", signal);
}
