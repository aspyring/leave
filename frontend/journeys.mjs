/** Mutating regression for an empty, isolated issue 19 stack. Run before accessibility.mjs. */
import assert from "node:assert/strict";
import { chromium } from "playwright";
import { apiOrigin, base, setFixtureClock } from "./fixture-clock.mjs";

const password = process.env.UI19_PASSWORD;
assert(password, "Supply the isolated demo password.");
const browser = await chromium.launch({ executablePath: process.env.UI19_CHROMIUM });
const button = (page, name) => page.getByRole("button", { name, exact: true });
const enter = locator => locator.press("Enter");
const act = (page, name) => enter(button(page, name));
const see = (page, text) => page.getByText(text).first().waitFor();
const day = (page, date) => page.getByRole("button", { name: new RegExp(", " + date) });
const row = (page, id) => page.locator("li button").filter({ has: page.getByText(new RegExp("#" + id + "$")) });
const jan = number => number + " January 2027";
const dec = number => number + " December 2026";

/** Keep the three cookie jars separate and refuse requests to the normal development API. */
async function login(account) {
  const context = await browser.newContext({ timezoneId: "America/Los_Angeles" });
  const page = await context.newPage();
  context.setDefaultTimeout(7000);
  await page.context().route("**/api/**", route =>
    new URL(route.request().url()).origin === apiOrigin ? route.continue() : route.abort());
  await page.goto(base + "/login");
  await page.locator("#email").fill(account + "@example.test");
  await page.locator("#password").fill(password);
  await act(page, "Sign in");
  await page.locator("h2").first().waitFor();
  // Load the zoned calendar with native Date before freezing the form clock.
  await setFixtureClock(page);
  return page;
}

/** Move by whole months using the actual navigation buttons. */
async function move(page, months) {
  await page.getByRole("dialog").waitFor();
  const controls = page.locator("nav button");
  for (let i = 0; i < Math.abs(months); i++) {
    await enter(months > 0 ? controls.last() : controls.first());
  }
}

/** Pick dates without relying on a second click dismissing the popover. */
async function select(page, start, end, months = 1) {
  await enter(page.locator("#dates"));
  await move(page, months);
  await enter(day(page, start));
  if (end) await enter(day(page, end));
  else if (await button(page, "Use this day").count()) await act(page, "Use this day");
  await act(page, "Done");
  await page.locator("#dates:focus").waitFor();
}

/** Start with verified booking and holiday data rather than racing the reads. */
async function form(page, type = "Annual") {
  await act(page, "New request");
  await page.locator("#leaveTypeCode").selectOption(type);
  await page.locator("form").getByText(/Loading/).first().waitFor({ state: "hidden" });
  await see(page, /working days? available/);
}

/** Match the saved identifier to a fresh list, not just the success toast. */
async function submit(page) {
  const response = page.waitForResponse(r => r.url().endsWith("/employee/requests") && r.request().method() === "POST");
  await act(page, "Submit request");
  const saved = await response;
  assert.equal(saved.status(), 201);
  const { id, daysTaken } = await saved.json();
  await row(page, id).getByText("Pending").waitFor();
  console.log("Pending", id, daysTaken);
  return id;
}

/** Compare the page and nested list widths with their visible bounds. */
async function fit(page) {
  for (const width of [320, 768, 1280]) {
    await page.setViewportSize({ width, height: 850 });
    assert.deepEqual(await page.locator("html, [data-dashboard], article, li button, dd, [role=alertdialog]")
      .evaluateAll(nodes => nodes.filter(n => n.scrollWidth > n.clientWidth + 1).map(n => n.tagName)), [], String(width));
  }
}

/** Cover inactive days, a year boundary, explicit clearing and an API balance refusal. */
async function boundaries(page) {
  await form(page, "Sick");
  await enter(page.locator("#dates"));
  assert(await day(page, dec(21)).isDisabled());
  await enter(day(page, dec(31)));
  await move(page, 1);
  await enter(day(page, jan(4)));
  await act(page, "Done");
  await see(page, /same calendar year/);
  await enter(page.locator("#dates"));
  await act(page, "Clear dates");
  await act(page, "Done");
  await see(page, "Choose dates");
  await select(page, dec(25), null, 0);
  await see(page, /No working days/);
  await select(page, dec(26), dec(27), 0);
  await see(page, /No working days/);
  await select(page, jan(4), jan(29));
  await see(page, /Not enough leave/);
  await act(page, "Submit request");
  await see(page, /Insufficient sick leave/);
  await act(page, "My requests");
  await see(page, "No requests yet");
  console.log("Date and balance boundaries passed");
}

try {
  const employee = await login("employee1");
  // The IDs below are intentional: never continue with existing or unexpected fixtures.
  await see(employee, "No requests yet");
  await boundaries(employee);
  await form(employee);
  await employee.getByLabel("Half day").check();
  await enter(employee.locator("#dates"));
  assert(await day(employee, dec(25)).isDisabled());
  assert(await day(employee, dec(26)).isDisabled());
  await move(employee, 1);
  await enter(day(employee, jan(7)));
  await act(employee, "Done");
  await act(employee, "Submit request");
  await see(employee, "Select a period.");
  await employee.getByLabel(/Morning/).check();
  await see(employee, /Estimated duration: 0.5/);
  const morning = await submit(employee);
  assert.equal(morning, 1);
  await see(employee, /21.5 working days available/);
  await form(employee);
  await select(employee, jan(6), jan(8));
  await see(employee, /overlap a pending/);
  await act(employee, "My requests");
  for (const date of [11, 12, 13]) {
    await form(employee);
    await select(employee, jan(date));
    await submit(employee);
  }
  await see(employee, /18.5 working days available/);
  await enter(row(employee, morning));
  await see(employee, /Morning/);
  await act(employee, "My requests");

  const manager = await login("manager");
  const reason = "Team cover <&> " + "R".repeat(1200);
  await enter(row(manager, 3));
  await act(manager, "Approve");
  await enter(row(employee, 3));
  await act(employee, "Cancel request");
  await act(employee, "Keep request");
  await act(employee, "Cancel request");
  await act(employee, "Confirm cancellation");
  await see(employee, "Cancelled");
  await see(employee, /19.5 working days available/);
  assert.equal(await button(employee, "Cancel request").count(), 0);
  await act(manager, "Confirm approval");
  await see(manager, /has changed or is no longer pending/);
  await act(employee, "My requests");
  await enter(row(manager, 1));
  await act(manager, "Approve");
  await act(manager, "Cancel");
  await act(manager, "Approve");
  await act(manager, "Confirm approval");
  await see(manager, "Request #1 approved.");
  await enter(row(manager, 2));
  await act(manager, "Reject");
  await manager.locator("textarea").fill("  " + reason + "  ");
  await fit(manager);
  await act(manager, "Confirm rejection");
  await see(manager, "Request #2 rejected.");
  await act(employee, "Refresh");
  await see(employee, /20.5 working days available/);
  await enter(row(employee, 2));
  await see(employee, reason);
  await fit(employee);
  await act(employee, "My requests");
  console.log("Cancellation, stale approval, approval and rejection passed");

  const second = await login("employee2");
  const longName = "Z".repeat(120);
  await see(second, longName);
  await fit(second);
  for (const period of ["Morning", "Afternoon"]) {
    await form(second, period === "Morning" ? "Annual" : "Sick");
    await second.getByLabel("Half day").check();
    await select(second, jan(8));
    if (period === "Afternoon") assert(await second.getByLabel(/Morning/).isDisabled());
    await second.getByLabel(new RegExp(period)).check();
    await submit(second);
  }
  await see(second, /14.5 working days available/);
  await form(second);
  await second.getByLabel("Half day").check();
  await enter(second.locator("#dates"));
  await move(second, 1);
  assert(await day(second, jan(8)).isDisabled());
  await second.keyboard.press("Escape");
  await act(second, "My requests");
  await act(manager, "Refresh");
  await row(manager, 6).waitFor();
  assert((await row(manager, 6).innerText()).includes(longName));
  await fit(manager);
  await enter(row(manager, 6));
  await see(manager, /Afternoon/);
  await fit(manager);
  await act(manager, "Reject");
  await manager.locator("textarea").fill(reason);
  await fit(manager);
  // Lose the response only after the API has committed; the UI must reconcile by reading.
  await manager.route("**/6/reject", async route => {
    const response = await route.fetch();
    assert.equal(response.status(), 200);
    await route.abort();
  }, { times: 1 });
  await act(manager, "Confirm rejection");
  await see(manager, /Could not confirm the decision/);
  await act(manager, "Decision history");
  await row(manager, 6).waitFor();
  await fit(manager);
  await enter(row(manager, 6));
  await see(manager, reason);
  await fit(manager);
  assert.equal(await button(manager, "Reject").count(), 0);
  await act(manager, "Back to history");
  await act(second, "Refresh");
  await see(second, "15 working days available");
  await enter(row(second, 6));
  await see(second, reason);
  await fit(second);
  console.log("Complementary bookings, lost receipt and long content passed");

  // Supersede a held list read. Its late unauthorised response must not sign out the new view.
  const held = Promise.withResolvers();
  const release = Promise.withResolvers();
  const finished = Promise.withResolvers();
  await employee.route("**/employee/requests", async route => {
    held.resolve();
    await release.promise;
    await route.fulfill({ status: 401 });
    finished.resolve();
  }, { times: 1 });
  await act(employee, "Refresh");
  await held.promise;
  await see(employee, /Loading leave data/);
  await form(employee);
  release.resolve();
  await finished.promise;
  await select(employee, jan(14));
  let attempts = 0;
  employee.on("request", request => {
    if (request.method() === "POST" && request.url().endsWith("/employee/requests")) attempts++;
  });
  await employee.route("**/employee/requests", route => route.abort(), { times: 1 });
  await act(employee, "Submit request");
  const warning = employee.getByText(/confirm whether your request was saved/);
  await warning.waitFor();
  assert(await button(employee, "Submit request").isDisabled());
  await employee.keyboard.press("Enter");
  await employee.keyboard.press("Enter");
  assert.equal(attempts, 1);
  await act(employee, "My requests");
  await row(employee, 4).waitFor();
  assert.equal(await employee.locator("li button").count(), 4);
  console.log("Obsolete read and unconfirmed submission passed");

  await employee.route("**/employee/requests/4", route => route.fulfill({ status: 503 }), { times: 1 });
  await enter(row(employee, 4));
  await see(employee, /Could not load your leave data/);
  assert.equal(await button(employee, "Cancel request").count(), 0);
  await act(employee, "Refresh");
  await button(employee, "Cancel request").waitFor();
  await act(employee, "My requests");
  await row(employee, 4).waitFor();
  await employee.route("**/employee/requests", route => route.fulfill({ status: 503 }), { times: 1 });
  await employee.route("**/public-holidays?year=2027", route => route.fulfill({ status: 503 }), { times: 1 });
  await form(employee);
  await see(employee, /Bookings unavailable/);
  await act(employee, "Refresh availability");
  await employee.getByText(/Bookings unavailable/).waitFor({ state: "hidden" });
  await enter(employee.locator("#dates"));
  const month = employee.getByRole("combobox", { name: /Choose the Month/ });
  const year = employee.getByRole("combobox", { name: /Choose the Year/ });
  await year.press("End");
  await month.press("Home");
  await act(employee.getByRole("dialog"), "Retry holidays");
  await see(employee, "New Year");
  await month.press("ArrowDown");
  await month.press("ArrowDown");
  await see(employee, /Eid-Ul-Fitr.*provisional/);
  await enter(day(employee, "9 March 2027"));
  await enter(day(employee, "11 March 2027"));
  await act(employee, "Done");
  await see(employee, /Estimated duration: 2 working days/);
  await enter(employee.locator("#dates"));
  await move(employee, -1);
  await employee.keyboard.press("Escape");
  await see(employee, /Estimated duration: 2 working days/);
  await act(employee, "My requests");
  await form(employee);
  await select(employee, dec(22), null, 0);
  await see(employee, /Estimated duration: 1 working day/);
  // Advance an already mounted form, not the server or DayPicker's initial date constructors.
  await setFixtureClock(employee, true);
  const resume = () => employee.evaluate(() => document.dispatchEvent(new Event("visibilitychange")));
  await resume();
  await see(employee, /cannot be before today in Mauritius/);
  const tab = await employee.context().newPage();
  await tab.goto(base + "/employee");
  await act(tab, "Sign out");
  await tab.locator("#email").fill("employee2@example.test");
  await tab.locator("#password").fill(password);
  await act(tab, "Sign in");
  await row(tab, 6).waitFor();
  await resume();
  await row(employee, 6).waitFor();
  assert.equal(await employee.locator("#dates").count() + await row(employee, 4).count(), 0);
  await act(tab, "Sign out");
  await tab.locator("#email").waitFor();
  await resume();
  await see(employee, /session is no longer valid/);
  assert.equal(await employee.locator("[data-dashboard]").count(), 0);

  // The first tab can miss the signed-out interval. Check the destination, not
  // just removal of the old form, and prove the manager's session still works.
  await employee.locator("#email").fill("employee1@example.test");
  await employee.locator("#password").fill(password);
  await act(employee, "Sign in");
  await row(employee, 4).waitFor();
  await act(employee, "New request");
  await tab.goto(base + "/employee");
  await act(tab, "Sign out");
  await tab.locator("#email").fill("manager@example.test");
  await tab.locator("#password").fill(password);
  await act(tab, "Sign in");
  await row(tab, 4).waitFor();
  await resume();
  await see(employee, /role changed in another tab/);
  assert.equal(employee.url(), base + "/login");
  assert.equal(await employee.locator("[data-dashboard]").count(), 0);
  await act(tab, "Refresh");
  await row(tab, 5).waitFor();
  console.log("Read recovery, dropdowns, rollover and shared cookies passed");
} finally {
  await browser.close();
}
