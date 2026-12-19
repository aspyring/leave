import { apiRequest } from "@/lib/api";
import { readBalances } from "@/lib/balances";

import { readRequest, type LeaveInput, type LeaveRequest } from "@/lib/leave";

const path = "/api/employee/requests";

export async function getBalances(year: number, signal: AbortSignal) {
  const response = await apiRequest(`/api/employee/balances?year=${year}`, { method: "GET", signal });
  return readBalances(await response.json(), year);
}

export async function listRequests(signal: AbortSignal): Promise<LeaveRequest[]> {
  const response = await apiRequest(path, { method: "GET", signal });
  const rows = await response.json();
  if (!Array.isArray(rows)) throw new Error("Unexpected request list");
  return rows.map(readRequest);
}

export async function getRequest(id: number, signal: AbortSignal) {
  const response = await apiRequest(`${path}/${id}`, { method: "GET", signal });
  const request = readRequest(await response.json());
  if (request.id !== id) throw new Error("Unexpected request ID");
  return request;
}

export async function cancelRequest({ id, version }: LeaveRequest) {
  const response = await apiRequest(`${path}/${id}/cancel`, {
    method: "POST",
    body: { reviewedVersion: version },
  });
  const saved = readRequest(await response.json());
  if (saved.id !== id || saved.status !== "Cancelled" || saved.version !== version + 1) {
    throw new Error("Unexpected cancellation result");
  }
}

export async function submitRequest({ leaveTypeCode, startDate, endDate }: LeaveInput) {
  const response = await apiRequest(path, {
    method: "POST",
    body: { leaveTypeCode, startDate, endDate },
  });
  return readRequest(await response.json());
}
