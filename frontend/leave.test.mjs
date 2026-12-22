import assert from "node:assert/strict";
import test from "node:test";
import { checkDetails, readRequest } from "./src/lib/leave.ts";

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

/** Stored periods are calendar dates, not a request to reapply today's holiday policy. */
test("historical dates must exist, be ordered and share a year", () => {
  const row = { ...saved, dayPart: "FullDay", daysTaken: 1, startDate: "2024-02-29", endDate: "2024-03-04" };
  checkDetails(row);
  for (const startDate of ["2024-02-30", "2024-03-05", "2023-12-31", null, ["2024-02-29"]]) {
    assert.throws(() => checkDetails({ ...row, startDate }));
  }
});

/** Cancellation must not acquire manager metadata; only rejection carries a reason. */
test("employee history and decision receipts respect the saved decision constraints", () => {
  const row = { ...saved, dayPart: "FullDay", daysTaken: 1, decidedAt: null, decidedById: null, rejectionReason: null };
  const decision = { ...row, status: "Approved", decidedAt: saved.updatedAt, decidedById: 5 };
  for (const status of ["Pending", "Cancelled"]) {
    readRequest({ ...row, status });
    assert.throws(() => readRequest({ ...decision, status }));
  }
  readRequest(decision);
  readRequest({ ...decision, status: "Rejected", rejectionReason: "Cover required" });
  assert.throws(() => readRequest({ ...decision, decidedAt: null }));
  assert.throws(() => readRequest({ ...decision, rejectionReason: "Unexpected" }));
  assert.throws(() => readRequest({ ...decision, status: "Rejected", rejectionReason: " " }));
});
