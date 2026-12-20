/** The only editable submission fields. Both dates are calendar strings, not instants. */
export type LeaveInput = {
  leaveTypeCode: "Annual" | "Sick";
  startDate: string;
  endDate: string;
};

/** Shared snapshot data. Keep the server version with the details the user actually reviewed. */
export type LeaveDetails = LeaveInput & {
  id: number;
  dayPart: "FullDay";
  daysTaken: number;
  status: "Pending" | "Approved" | "Rejected" | "Cancelled";
  createdAt: string;
  updatedAt: string;
  version: number;
};

/** An employee history entry or decision receipt, with nullable manager decision metadata. */
export type LeaveRequest = LeaveDetails & {
  decidedById: number | null;
  decidedAt: string | null;
  rejectionReason: string | null;
};

/**
 * Checks the common response shape, including whole working days and date formatting. This is not
 * calendar validation or a check of business eligibility.
 * @throws Error for unsupported or malformed display data.
 */
export function checkDetails(data: LeaveDetails) {
  if (!Number.isSafeInteger(data?.id) ||
      !["Annual", "Sick"].includes(data.leaveTypeCode) ||
      !["Pending", "Approved", "Rejected", "Cancelled"].includes(data.status) ||
      data.dayPart !== "FullDay" || !Number.isInteger(data.daysTaken) || data.daysTaken <= 0 ||
      !Number.isInteger(data.version) || data.version <= 0 ||
      ![data.startDate, data.endDate].every(date => /^\d{4}-\d{2}-\d{2}$/.test(date)) ||
      !Number.isFinite(Date.parse(data.createdAt)) ||
      !Number.isFinite(Date.parse(data.updatedAt))) {
    throw new Error("Unexpected leave details");
  }
}

/**
 * Checks the additional nullable decision fields before rendering a saved request.
 * @returns The supplied snapshot without inferring an outcome from missing fields.
 */
export function readRequest(data: LeaveRequest) {
  checkDetails(data);
  if ((data.decidedAt !== null && !Number.isFinite(Date.parse(data.decidedAt))) ||
      (data.decidedById !== null && !Number.isSafeInteger(data.decidedById)) ||
      (data.rejectionReason !== null && typeof data.rejectionReason !== "string")) {
    throw new Error("Unexpected leave request response");
  }
  return data;
}
