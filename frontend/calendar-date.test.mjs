import assert from "node:assert/strict";
import test from "node:test";
import { calendarDate, calendarKey, displayDate } from "./src/lib/calendar-date.ts";

/** Each boundary must round-trip even where the UTC instant is on the previous date. */
test("Mauritius picker dates remain stable across months and years", () => {
  for (const key of ["2026-12-31", "2027-01-01", "2027-02-28", "2027-03-01", "2027-03-10"]) {
    assert.equal(calendarKey(calendarDate(key)), key);
  }
  assert.equal(calendarKey(new Date("2026-12-31T19:59:59Z")), "2026-12-31");
  assert.equal(calendarKey(new Date("2026-12-31T20:00:00Z")), "2027-01-01");
  assert.equal(displayDate("2027-03-10"), "10 Mar 2027");
});
