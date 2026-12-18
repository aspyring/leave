import { apiRequest } from "@/lib/api";

export type LeaveInput = {
  leaveTypeCode: "Annual" | "Sick";
  startDate: string;
  endDate: string;
};

export type LeaveRequest = LeaveInput & {
  id: number;
  dayPart: "FullDay";
  daysTaken: number;
  status: "Pending" | "Approved" | "Rejected" | "Cancelled";
  createdAt: string;
  updatedAt: string;
  decidedById: number | null;
  decidedAt: string | null;
  rejectionReason: string | null;
  version: number;
};

const path = "/api/employee/requests";

function readRequest(data: LeaveRequest) {
  if (!Number.isSafeInteger(data?.id) ||
      !["Annual", "Sick"].includes(data.leaveTypeCode) ||
      !["Pending", "Approved", "Rejected", "Cancelled"].includes(data.status) ||
      !Number.isFinite(data.daysTaken) ||
      ![data.startDate, data.endDate].every(date => /^\d{4}-\d{2}-\d{2}$/.test(date)) ||
      !Number.isFinite(Date.parse(data.createdAt)) ||
      (data.decidedAt !== null && !Number.isFinite(Date.parse(data.decidedAt))) ||
      (data.decidedById !== null && !Number.isSafeInteger(data.decidedById)) ||
      (data.rejectionReason !== null && typeof data.rejectionReason !== "string")) {
    throw new Error("Unexpected leave request response");
  }
  return data;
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

export async function submitRequest({ leaveTypeCode, startDate, endDate }: LeaveInput) {
  const response = await apiRequest(path, {
    method: "POST",
    body: { leaveTypeCode, startDate, endDate },
  });
  return readRequest(await response.json());
}
