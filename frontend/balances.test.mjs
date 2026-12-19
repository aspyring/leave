import test from "node:test";
import assert from "node:assert/strict";
import { readBalances } from "./src/lib/balances.ts";

const annual = { calendarYear: 2027, leaveTypeCode: "Annual", allocatedDays: 22, remainingDays: 0 };
const sick = { calendarYear: 2027, leaveTypeCode: "Sick", allocatedDays: 15, remainingDays: 14.5 };

test("zero and half-day amounts are valid snapshots", () => {
  assert.deepEqual(readBalances([annual, sick], 2027), [annual, sick]);
});

for (const [name, rows] of [
  ["wrong year", [{ ...annual, calendarYear: 2026 }, sick]],
  ["missing type", [annual]],
  ["duplicate type", [sick, sick]],
  ["negative", [annual, { ...sick, remainingDays: -1 }]],
  ["over-restored", [annual, { ...sick, remainingDays: 16 }]],
  ["wrong precision", [annual, { ...sick, remainingDays: 1.3 }]],
  ["invalid amount", [annual, { ...sick, allocatedDays: "15" }]],
  ["missing body", null],
]) {
  test(`rejects ${name}`, () => assert.throws(() => readBalances(rows, 2027)));
}
