import { allocationYears } from "./src/lib/balances.ts";

/**
 * Anchor both scripts three days before the seeded Christmas holiday and advance
 * to the following Mauritius midnight for the rollover probe. The API clock and
 * the browser's real cookie lifetime are not changed by this calendar fixture.
 */
export async function setFixtureClock(page, nextMidnight = false) {
  const christmas = Date.UTC(allocationYears[0], 11, 25);
  const hour = nextMidnight ? 20 : 8;
  await page.clock.setFixedTime(new Date(christmas - 3 * 86_400_000 + hour * 3_600_000));
}
