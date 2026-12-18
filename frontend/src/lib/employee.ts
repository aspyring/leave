import { apiRequest } from "@/lib/api";

import { readRequest, type LeaveInput, type LeaveRequest } from "@/lib/leave";

const path = "/api/employee/requests";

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

export async function submitRequest({ leaveTypeCode, startDate, endDate }: LeaveInput) {
  const response = await apiRequest(path, {
    method: "POST",
    body: { leaveTypeCode, startDate, endDate },
  });
  return readRequest(await response.json());
}
