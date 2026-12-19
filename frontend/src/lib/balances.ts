export const allocationYears = [2026, 2027];

export type Balance = {
  leaveTypeCode: "Annual" | "Sick";
  calendarYear: number;
  allocatedDays: number;
  remainingDays: number;
};

export function readBalances(rows: unknown, year: number): Balance[] {
  if (!Array.isArray(rows) || rows.length !== 2 ||
      !rows.every((row, i) => row?.leaveTypeCode === (i === 0 ? "Annual" : "Sick") &&
        row.calendarYear === year && typeof row.allocatedDays === "number" && typeof row.remainingDays === "number" &&
        Number.isSafeInteger(row.allocatedDays * 2) && Number.isSafeInteger(row.remainingDays * 2) &&
        row.remainingDays >= 0 && row.remainingDays <= row.allocatedDays)) {
    throw new Error("Unexpected leave balances");
  }
  return rows;
}
