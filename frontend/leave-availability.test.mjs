import assert from "node:assert/strict";
import test from "node:test";
import { conflicts, occupied } from "./src/lib/leave-availability.ts";

/** Booking lies between two free endpoints. A missing snapshot must remain distinguishable. */
const date = "2027-03-11";
const morning = { startDate: date, endDate: date, status: "Pending", dayPart: "Morning" };
const afternoon = { ...morning, status: "Approved", dayPart: "Afternoon" };

test("availability checks the interior of ranges and ignores released bookings", () => {
  assert.equal(occupied(undefined, date, date), undefined);
  assert.equal(occupied([morning], "2027-03-09", "2027-03-15"), "Morning");
  assert.equal(occupied([morning, afternoon], date, date), "FullDay");
  assert.equal(occupied([{ ...morning, status: "Rejected" }, { ...afternoon, status: "Cancelled" }], date, date), null);
  assert.equal(occupied([morning], "2027-03-12", "2027-03-15"), null);
});

test("only opposite halves of an occupied date are compatible", () => {
  for (const first of ["FullDay", "Morning", "Afternoon"]) {
    for (const next of ["FullDay", "Morning", "Afternoon"]) {
      assert.equal(conflicts(first, next), !["Morning-Afternoon", "Afternoon-Morning"].includes(first + "-" + next));
    }
  }
});
