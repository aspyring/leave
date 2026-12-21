import type { DayPart, LeaveDetails } from "./leave";

/** Active requests are already scoped to the signed-in employee by the API. */
export type Occupancy = Pick<LeaveDetails, "startDate" | "endDate" | "dayPart" | "status">;

/**
 * Checks the entire inclusive interval, including excluded holidays and weekends.
 * Undefined means there is no trustworthy snapshot, not that a date is free.
 */
export function occupied(rows: Occupancy[] | undefined, start: string, end: string): DayPart | undefined | null {
  if (!rows) return undefined;
  let found: DayPart | null = null;
  for (const row of rows) {
    if (row.status !== "Pending" && row.status !== "Approved") continue;
    if (row.startDate > end || row.endDate < start) continue;
    if (row.dayPart === "FullDay" || (found && found !== row.dayPart)) return "FullDay";
    found = row.dayPart;
  }
  return found;
}

/** A whole range needs both halves; one logical period can coexist with its opposite. */
export function conflicts(booked: DayPart | null | undefined, part: DayPart) {
  return !!booked && (booked === "FullDay" || part === "FullDay" || booked === part);
}
