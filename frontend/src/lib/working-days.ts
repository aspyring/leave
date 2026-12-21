/** Use the assessment time zone even when the browser is in another calendar day. */
const businessDate = new Intl.DateTimeFormat("en-CA", {
  timeZone: "Indian/Mauritius", year: "numeric", month: "2-digit", day: "2-digit",
});

/**
 * Builds a sortable date from named parts rather than relying on locale-specific punctuation.
 * @param now - The instant to interpret in Mauritius, injectable for midnight boundary tests.
 */
export function todayInMauritius(now = new Date()) {
  const parts = Object.fromEntries(businessDate.formatToParts(now).map(({ type, value }) => [type, value]));
  return `${parts.year}-${parts.month}-${parts.day}`;
}

/**
 * Round-trips a date through UTC to reject impossible inputs that JavaScript would normalise into
 * the next month.
 */
export function isCalendarDate(value: string) {
  if (typeof value !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith("0000")) return false;
  const date = new Date(value);
  return Number.isFinite(date.getTime()) && date.toISOString().startsWith(value);
}

/** A published name and its display qualifier, keyed by a Mauritius date rather than an instant. */
export type HolidayCalendar = ReadonlyMap<string, { name: string; provisional: boolean }>;

/**
 * Rejects empty, out-of-year, duplicate or unordered entries before displaying any of them.
 * The API checks completeness against the reviewed reference; the browser has no copy of it.
 * @param rows - Untrusted annual response.
 * @param year - The year requested by this form.
 * @returns The validated calendar in chronological order.
 * @throws Error when the response cannot safely be used for a preview.
 */
export function readHolidays(rows: unknown, year: number): HolidayCalendar {
  if (!Array.isArray(rows) || !rows.length) throw new Error("Missing holiday calendar");
  const calendar = new Map<string, { name: string; provisional: boolean }>();
  let previous = "";
  for (const row of rows) {
    if (typeof row?.date !== "string" || !isCalendarDate(row.date) || Number(row.date.slice(0, 4)) !== year ||
        row.date <= previous || typeof row.name !== "string" || !row.name.trim() ||
        typeof row.provisional !== "boolean") throw new Error("Invalid holiday calendar");
    calendar.set(row.date, { name: row.name, provisional: row.provisional });
    previous = row.date;
  }
  return calendar;
}

/** Uses UTC calendar arithmetic so the browser's local time zone cannot shift a date. */
export function isWeekend(date: Date) {
  const weekday = date.getUTCDay();
  return weekday === 0 || weekday === 6;
}

/**
 * Previews the inclusive charge only with a calendar. The API rechecks dates, overlaps and
 * balances under lock.
 * @param start - First date in YYYY-MM-DD form.
 * @param end - Last date in the same year.
 * @param holidays - The calendar, undefined when unavailable, or "unsupported" outside the allocation years.
 * @param today - Mauritius business date for the past-date check.
 * @returns Field errors and a nullable estimate. Zero means a verified non-working range.
 */
export function assessDates(start: string, end: string, holidays: HolidayCalendar | undefined | "unsupported",
  today = todayInMauritius()) {
  const errors: { startDate?: string; endDate?: string } = {};
  if (!isCalendarDate(start)) errors.startDate = "Enter a valid start date.";
  else if (start >= "9999-12-31") errors.startDate = "Choose an earlier start date.";
  else if (start < today) errors.startDate = "Start date cannot be before today in Mauritius.";

  if (!isCalendarDate(end)) errors.endDate = "Enter a valid end date.";
  else if (end >= "9999-12-31") errors.endDate = "Choose an earlier end date.";
  else if (start && end < start) errors.endDate = "End date must be on or after start date.";
  else if (start && start.slice(0, 4) !== end.slice(0, 4)) {
    errors.endDate = "Choose dates in the same calendar year.";
  }
  if (errors.startDate || errors.endDate) return { errors, days: null };
  // As on the API, invalid bounds win over coverage, which in turn wins over weekend-only dates.
  if (holidays === "unsupported") {
    return { errors: { startDate: "Choose dates in 2026 or 2027." }, days: null };
  }

  // ISO date-only strings parse at UTC midnight. Traverse at most one calendar year.
  const last = Date.parse(end);
  let days = 0;
  for (const date = new Date(start); date.getTime() <= last; date.setUTCDate(date.getUTCDate() + 1)) {
    if (!isWeekend(date) && !holidays?.has(date.toISOString().slice(0, 10))) days++;
  }
  // A weekend-only period is invalid even offline. Never expose a weekday-only fallback charge.
  if (!days) errors.endDate = "No working days selected. Include at least one working day.";
  return { errors, days: holidays ? days : null };
}
