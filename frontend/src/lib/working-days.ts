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
function isCalendarDate(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith("0000")) return false;
  const date = new Date(value);
  return Number.isFinite(date.getTime()) && date.toISOString().startsWith(value);
}

/**
 * Previews the inclusive weekday charge without subtracting public holidays. The API rechecks
 * dates, overlaps and balances under lock.
 * @param start - First date in YYYY-MM-DD form.
 * @param end - Last date in the same year.
 * @param today - Mauritius business date for the past-date check.
 * @returns Field errors and either null for invalid bounds, zero for a weekend-only range or the
 * estimated charge.
 */
export function assessDates(start: string, end: string, today = todayInMauritius()) {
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

  // ISO date-only strings parse at UTC midnight. Traverse at most one calendar year.
  const last = Date.parse(end);
  let days = 0;
  for (const date = new Date(start); date.getTime() <= last; date.setUTCDate(date.getUTCDate() + 1)) {
    const weekday = date.getUTCDay();
    if (weekday !== 0 && weekday !== 6) days++;
  }
  if (!days) errors.endDate = "No working days selected. Include at least one weekday.";
  return { errors, days };
}
