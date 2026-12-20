import assert from "node:assert/strict";
import test from "node:test";
import { assessDates, todayInMauritius } from "./src/lib/working-days.ts";

/** Fix today to a Monday so the estimates remain reproducible regardless of the machine clock. */
const today = "2027-02-01";
/** Check both the inclusive estimate and the warning for a valid range containing only a weekend. */
for (const [start, end, days] of [
  ["01", "01", 1], ["01", "05", 5], ["05", "08", 2], ["06", "07", 0],
  ["06", "08", 1], ["05", "07", 1], ["05", "15", 7],
]) {
  test(`February 2027: ${start} to ${end}`, () => {
    const result = assessDates(`2027-02-${start}`, `2027-02-${end}`, today);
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
    const result = assessDates(start, end, today);
    assert.equal(result.days, null);
    assert.ok(Object.keys(result.errors).length);
  });
}

/** Keep the leap weekday in the preview when the range crosses into March. */
test("leap Tuesday counts across the month boundary", () => {
  assert.equal(assessDates("2028-02-28", "2028-03-01", today).days, 3);
});

/** Probe adjacent instants across local midnight while the UTC calendar year remains unchanged. */
test("Mauritius new year starts at 20:00 UTC", () => {
  assert.equal(todayInMauritius(new Date("2026-12-31T19:59:59Z")), "2026-12-31");
  assert.equal(todayInMauritius(new Date("2026-12-31T20:00:00Z")), "2027-01-01");
});
