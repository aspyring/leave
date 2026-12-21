import { readHolidays } from "@/lib/working-days";
import { apiRequest } from "@/lib/api";
import { readBalances } from "@/lib/balances";

import { readRequest, type LeaveInput, type LeaveRequest } from "@/lib/leave";

/** The API derives ownership from the session rather than a client-supplied employee key. */
const path = "/api/employee/requests";

/** Reads a full year so changing days or leave type does not require another holiday request. */
export async function getHolidays(year: number, signal: AbortSignal) {
  const response = await apiRequest(`/api/employee/public-holidays?year=${year}`, { method: "GET", signal });
  return readHolidays(await response.json(), year);
}

/** Loads and validates the complete entitlement pair for the selected year. */
export async function getBalances(year: number, signal: AbortSignal) {
  const response = await apiRequest(`/api/employee/balances?year=${year}`, { method: "GET", signal });
  return readBalances(await response.json(), year);
}

/** Reads personal history in server order, rejecting the list if any entry fails decoding. */
export async function listRequests(signal: AbortSignal): Promise<LeaveRequest[]> {
  const response = await apiRequest(path, { method: "GET", signal });
  const rows = await response.json();
  if (!Array.isArray(rows)) throw new Error("Unexpected request list");
  return rows.map(readRequest);
}

/** Fetches the selected snapshot afresh and checks its key before displaying cancellation controls. */
export async function getRequest(id: number, signal: AbortSignal) {
  const response = await apiRequest(`${path}/${id}`, { method: "GET", signal });
  const request = readRequest(await response.json());
  if (request.id !== id) throw new Error("Unexpected request ID");
  return request;
}

/**
 * Submits only the reviewed version for the selected request.
 * @throws Error if the response does not confirm cancellation of that exact revision. Read the
 * saved state before considering another attempt.
 */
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

/**
 * Sends only the dates, category and explicit period. The returned snapshot supplies the authoritative duration, status
 * and identifier.
 */
export async function submitRequest({ leaveTypeCode, startDate, endDate, dayPart }: LeaveInput) {
  const response = await apiRequest(path, {
    method: "POST",
    body: { leaveTypeCode, startDate, endDate, dayPart },
  });
  const saved = readRequest(await response.json());
  if (saved.leaveTypeCode !== leaveTypeCode || saved.startDate !== startDate || saved.endDate !== endDate ||
      saved.dayPart !== dayPart || saved.status !== "Pending" || saved.version !== 1) {
    throw new Error("Unexpected submission receipt");
  }
  return saved;
}
