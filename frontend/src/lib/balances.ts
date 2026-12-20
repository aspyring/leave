/** Year choices mirror the fixed assessment policy (README D50), not a rolling two-year window. */
export const allocationYears = [2026, 2027];

/** One server snapshot. Remaining days already exclude Pending as well as Approved consumption. */
export type Balance = {
  leaveTypeCode: "Annual" | "Sick";
  calendarYear: number;
  allocatedDays: number;
  remainingDays: number;
};

/**
 * Checks both rows before showing either, so a partial or mismatched response cannot masquerade as
 * a zero allowance.
 * @param rows - Untrusted JSON in Annual then Sick order.
 * @param year - The year requested by this view.
 * @returns The complete pair, without recomputing usage on the client.
 * @throws Error for unexpected categories, years or amounts outside the supported bounds and
 * half-day increments.
 */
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
