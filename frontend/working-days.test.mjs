import assert from "node:assert/strict";
import test from "node:test";
import { assessDates, readHolidays, todayInMauritius } from "./src/lib/working-days.ts";

/** Fix today to a Monday so the estimates remain reproducible regardless of the machine clock. */
const today = "2027-02-01";
/** Check both the inclusive estimate and the warning for a valid range containing only a weekend. */
for (const [start, end, days] of [
  ["01", "01", 1], ["01", "05", 5], ["05", "08", 2], ["06", "07", 0],
  ["06", "08", 1], ["05", "07", 1], ["05", "15", 7],
]) {
  test(`February 2027: ${start} to ${end}`, () => {
    const result = assessDates(`2027-02-${start}`, `2027-02-${end}`, new Map(), today);
    assert.equal(result.days, days);
    assert.equal(Boolean(result.errors.endDate), days === 0);
  });
}

/** Invalid bounds must suppress the estimate entirely, distinct from an actual zero-day result. */
for (const [start, end] of [
  ["", today], [today, ""], ["invalid", today], [today, "2027-02-29"],
  ["2027-02-08", "2027-02-05"], [today, "2028-01-01"],
  ["2027-01-31", today], ["9999-12-30", "9999-12-31"],
]) {
  test(`no estimate for ${start} to ${end}`, () => {
    const result = assessDates(start, end, new Map(), today);
    assert.equal(result.days, null);
    assert.ok(Object.keys(result.errors).length);
  });
}

/** Keep the leap weekday in the preview when the range crosses into March. */
test("leap Tuesday counts across the month boundary", () => {
  assert.equal(assessDates("2028-02-28", "2028-03-01", new Map(), today).days, 3);
});

/** Compare the same calendar boundaries as the PostgreSQL submission tests. */
for (const [start, end, excluded, expected] of [
  ["2026-09-15", "2026-09-16", ["2026-09-15"], 1],
  ["2026-11-06", "2026-11-10", ["2026-11-08", "2026-11-09"], 2],
  ["2027-03-10", "2027-03-10", ["2027-03-10"], 0],
  ["2027-03-11", "2027-03-15", ["2027-03-12"], 2],
  ["2027-09-05", "2027-09-07", ["2027-09-05", "2027-09-06"], 1],
  ["2027-10-29", "2027-11-02", ["2027-10-29", "2027-11-01", "2027-11-02"], 0],
  ["2027-10-28", "2027-11-03", ["2027-10-29", "2027-11-01", "2027-11-02"], 2],
]) {
  test(`holiday-aware charge from ${start} to ${end}`, () => {
    const calendar = readHolidays(excluded.map(date => ({ date, name: "Holiday", provisional: false })),
      Number(start.slice(0, 4)));
    const result = assessDates(start, end, calendar, "2026-01-01");
    assert.equal(result.days, expected);
    assert.equal(Boolean(result.errors.endDate), expected === 0);
  });
}

/** Qualifiers are separate from the published name. Reject the whole response on any malformed row. */
test("validates the annual calendar before presenting it", () => {
  const row = { date: "2027-03-10", name: "Eid-Ul-Fitr", provisional: true };
  assert.deepEqual(readHolidays([row], 2027).get(row.date), { name: row.name, provisional: true });
  for (const rows of [null, [], [row, row], [row, { ...row, date: "2027-01-01" }],
    [{ ...row, date: "2026-03-10" }], [{ ...row, date: "2027-02-29" }], [{ ...row, name: " " }],
    [{ ...row, provisional: "false" }]]) {
    assert.throws(() => readHolidays(rows, 2027));
  }
});

/** An unavailable calendar cannot produce a numeric charge or block otherwise eligible dates. */
test("unavailable holidays retain independent validation only", () => {
  assert.deepEqual(assessDates("2027-03-11", "2027-03-15", undefined, today), { errors: {}, days: null });
  assert.ok(assessDates("2027-03-07", "2027-03-07", undefined, today).errors.endDate);
  assert.ok(assessDates("2027-03-11", "2027-03-10", undefined, today).errors.endDate);
});

/** Mirror the controlled API cases: coverage precedes weekend validation, not calendar bounds. */
test("an unsupported weekend reports the year rather than zero working days", () => {
  for (const date of ["2025-01-04", "2028-01-01", "2028-01-03"]) {
    const result = assessDates(date, date, "unsupported", "2025-01-01");
    assert.deepEqual(result, { errors: { startDate: "Choose dates in 2026 or 2027." }, days: null });
  }
  const cross = assessDates("2025-12-31", "2026-01-01", "unsupported", "2025-01-01");
  assert.equal(cross.errors.endDate, "Choose dates in the same calendar year.");
});

/** Probe adjacent instants across local midnight while the UTC calendar year remains unchanged. */
test("Mauritius new year starts at 20:00 UTC", () => {
  assert.equal(todayInMauritius(new Date("2026-12-31T19:59:59Z")), "2026-12-31");
  assert.equal(todayInMauritius(new Date("2026-12-31T20:00:00Z")), "2027-01-01");
});
