import { apiRequest } from "@/lib/api";
import { checkDetails, readRequest, type LeaveDetails } from "@/lib/leave";

export type PendingRequest = LeaveDetails & {
  employeeId: number;
  employeeDisplayName: string;
  status: "Pending";
};

export type Decision = { action: "approve" } | { action: "reject"; reason: string };

const path = "/api/manager/requests";

function readPending(data: PendingRequest) {
  checkDetails(data);
  if (data.status !== "Pending" || !Number.isSafeInteger(data.employeeId) ||
      typeof data.employeeDisplayName !== "string" || !data.employeeDisplayName.trim()) {
    throw new Error("Unexpected pending request");
  }
  return data;
}

export async function listPending(signal: AbortSignal): Promise<PendingRequest[]> {
  const response = await apiRequest(`${path}/pending`, { method: "GET", signal });
  const rows = await response.json();
  if (!Array.isArray(rows)) throw new Error("Unexpected pending list");
  return rows.map(readPending);
}

export async function getPending(id: number, signal: AbortSignal) {
  const response = await apiRequest(`${path}/${id}`, { method: "GET", signal });
  const request = readPending(await response.json());
  if (request.id !== id) throw new Error("Unexpected request ID");
  return request;
}

export async function decide({ id, version: reviewedVersion }: PendingRequest, decision: Decision) {
  const response = await apiRequest(`${path}/${id}/${decision.action}`, {
    method: "POST",
    body: decision.action === "approve" ? { reviewedVersion } : { reviewedVersion, reason: decision.reason },
  });
  const saved = readRequest(await response.json());
  if (saved.id !== id || saved.version !== reviewedVersion + 1 ||
      !saved.decidedAt || saved.decidedById === null ||
      (decision.action === "approve"
        ? saved.status !== "Approved" || saved.rejectionReason !== null
        : saved.status !== "Rejected" || !saved.rejectionReason)) {
    throw new Error("Unexpected decision response");
  }
  return saved;
}
