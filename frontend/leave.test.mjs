import assert from "node:assert/strict";
import test from "node:test";
import { checkDetails } from "./src/lib/leave.ts";

/** A previously charged date can now be a holiday; only the stored shape matters on reads. */
const saved = {
  id: 1, leaveTypeCode: "Annual", startDate: "2027-03-12", endDate: "2027-03-12",
  status: "Pending", version: 1, createdAt: "2026-12-20T12:00:00Z", updatedAt: "2026-12-20T12:00:00Z",
};

test("saved full and half days do not depend on today's holiday list", () => {
  for (const dayPart of ["FullDay", "Morning", "Afternoon"]) {
    checkDetails({ ...saved, dayPart, daysTaken: dayPart === "FullDay" ? 1 : 0.5 });
  }
});

test("invalid periods, inconsistent charges and multi-date halves fail before display", () => {
  for (const [dayPart, daysTaken] of [["FullDay", 0.5], ["FullDay", 0], ["Morning", 1],
    ["Afternoon", 0.25], ["Other", 0.5], [null, 1], [undefined, 0.5]]) {
    assert.throws(() => checkDetails({ ...saved, dayPart, daysTaken }));
  }
  assert.throws(() => checkDetails({ ...saved, dayPart: "Morning", daysTaken: 0.5, endDate: "2027-03-13" }));
});
