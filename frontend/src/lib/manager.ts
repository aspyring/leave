import { apiRequest } from "@/lib/api";
import { checkDetails, readRequest, type LeaveDetails } from "@/lib/leave";

/** The actionable queue projection includes employee identity but no decision history. */
export type PendingRequest = LeaveDetails & {
  employeeId: number;
  employeeDisplayName: string;
  status: "Pending";
};

/** Approval carries no explanation. Rejection requires text that the employee will see. */
export type Decision = { action: "approve" } | { action: "reject"; reason: string };

/** The role-protected queue and decision routes share this API prefix. */
const path = "/api/manager/requests";

/** Requires a Pending state and identifiable employee before offering decision controls. */
function readPending(data: PendingRequest) {
  checkDetails(data);
  if (data.status !== "Pending" || !Number.isSafeInteger(data.employeeId) ||
      typeof data.employeeDisplayName !== "string" || !data.employeeDisplayName.trim()) {
    throw new Error("Unexpected pending request");
  }
  return data;
}

/** Reads the shared queue in API order. An empty array means no work, not a failed read. */
export async function listPending(signal: AbortSignal): Promise<PendingRequest[]> {
  const response = await apiRequest(`${path}/pending`, { method: "GET", signal });
  const rows = await response.json();
  if (!Array.isArray(rows)) throw new Error("Unexpected pending list");
  return rows.map(readPending);
}

/** Reloads one Pending snapshot and verifies its identifier before review. */
export async function getPending(id: number, signal: AbortSignal) {
  const response = await apiRequest(`${path}/${id}`, { method: "GET", signal });
  const request = readPending(await response.json());
  if (request.id !== id) throw new Error("Unexpected request ID");
  return request;
}

/**
 * Confirms a single reviewed revision without substituting a newer version on conflict.
 * @param decision - The action and, only for rejection, its explanation.
 * @returns The saved snapshot with the expected next version, outcome and decision metadata.
 * @throws Error if the receipt does not confirm this action. A missing receipt is not proof of
 * rollback.
 */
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
