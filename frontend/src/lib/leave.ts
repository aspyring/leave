export type LeaveInput = {
  leaveTypeCode: "Annual" | "Sick";
  startDate: string;
  endDate: string;
};

export type LeaveDetails = LeaveInput & {
  id: number;
  dayPart: "FullDay";
  daysTaken: number;
  status: "Pending" | "Approved" | "Rejected" | "Cancelled";
  createdAt: string;
  updatedAt: string;
  version: number;
};

export type LeaveRequest = LeaveDetails & {
  decidedById: number | null;
  decidedAt: string | null;
  rejectionReason: string | null;
};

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

export function readRequest(data: LeaveRequest) {
  checkDetails(data);
  if ((data.decidedAt !== null && !Number.isFinite(Date.parse(data.decidedAt))) ||
      (data.decidedById !== null && !Number.isSafeInteger(data.decidedById)) ||
      (data.rejectionReason !== null && typeof data.rejectionReason !== "string")) {
    throw new Error("Unexpected leave request response");
  }
  return data;
}
