/**
 * Run against the isolated assessment UI only. Reads seeded accounts and saved fixtures;
 * the only real POSTs here authenticate and sign out. Data-changing journeys are separate.
 */
import assert from "node:assert/strict";
import { chromium } from "playwright";
import { apiOrigin, base, setFixtureClock } from "./fixture-clock.mjs";
import axe from "axe-core";
import { mkdir } from "node:fs/promises";

const password = process.env.UI19_PASSWORD;
assert(password, "Supply the isolated demo password as UI19_PASSWORD.");
const output = process.env.UI19_SCREENSHOTS;
if (output) await mkdir(output, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.UI19_CHROMIUM });
const problems = [];
let scans = 0;


/** Use the keyboard to reach a specific control, failing if the tab order never reaches it. */
async function reach(page, target, reverse = false) {
  await target.waitFor();
  for (let i = 0; i < 35; i++) {
    if (await target.evaluate(node => document.activeElement === node)) return;
    await page.keyboard.press(reverse ? "Shift+Tab" : "Tab");
  }
  throw new Error("Unreachable: " + target);
}

/** Assert focus after transitions, including the short portal dismissal animation. */
async function focused(locator) {
  await locator.and(locator.page().locator(":focus")).waitFor({ timeout: 2500 });
}

/** Sample the final, opaque sRGB paint, not the intended token. Refuse to guess through opacity. */
async function contrast(target, label, focus = false) {
  const { colour, surface, ratio } = await target.evaluate((element, ring) => {
    const style = getComputedStyle(element);
    if (ring && (style.outlineStyle === "none" || !element.matches(":focus-visible"))) {
      throw new Error("No visible keyboard outline");
    }
    const colour = ring ? style.outlineColor : style.color;
    let surface;
    for (let node = ring ? element.parentElement : element; node; node = node.parentElement) {
      const paint = getComputedStyle(node);
      if (paint.opacity !== "1") throw new Error("Non-opaque element");
      if (paint.backgroundColor !== "rgba(0, 0, 0, 0)") {
        surface = paint.backgroundColor;
        break;
      }
    }
    /** Linearise the three sRGB channels before weighting their relative luminance. */
    function luminance(rgb) {
      if (!rgb?.startsWith("rgb(")) throw new Error("Expected an opaque sRGB colour: " + rgb);
      const [r, g, b] = rgb.match(/\d+/g).map(channel => {
        const value = Number(channel) / 255;
        return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
      });
      return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }
    const a = luminance(colour);
    const b = luminance(surface);
    return { colour, surface, ratio: (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05) };
  }, focus);
  console.log(label, colour, surface, ratio.toFixed(2));
  assert(ratio >= (focus ? 3 : 4.5), label);
  return surface;
}

/** Check real text contrast and semantics after transitions, then check horizontal reflow. */
async function inspect(page, name, capture = true) {
  await page.waitForTimeout(320);
  if (!await page.evaluate(() => !!window.axe)) await page.addScriptTag({ content: axe.source });
  const violations = await page.evaluate(async () => {
    const { violations } = await window.axe.run();
    return violations.flatMap(v => v.nodes.map(n => [v.id, n.target.join(" "), n.failureSummary]));
  });
  scans++;
  for (const [rule, target, message] of violations) {
    problems.push({ name, rule, target, message });
  }
  if (capture && output) await page.screenshot({ path: output + "/" + name + ".png", fullPage: true, animations: "disabled" });
  for (const width of [1440, 1024, 768, 390, 320, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    await page.waitForTimeout(150);
    const overflow = await page.evaluate(() => [...document.querySelectorAll("html,main,article,form,li button,[role=dialog],[role=alertdialog],[role=grid]")]
      .filter(node => node.scrollWidth > node.clientWidth + 1).map(node => [node.tagName, node.clientWidth, node.scrollWidth]));
    if (overflow.length) problems.push({ name, width, overflow });
  }
  console.log(name, "scanned");
}

/** Each role has an independent cookie jar. Never capture entered credentials. */
async function login(theme, who) {
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 }, colorScheme: "light", hasTouch: true });
  page.setDefaultTimeout(10000);
  await page.context().route("**/api/**", route =>
    new URL(route.request().url()).origin === apiOrigin ? route.continue() : route.abort());
  page.on("pageerror", error => problems.push(error.message));
  page.on("console", message => {
    if (/hydration|did not match/i.test(message.text())) problems.push(message.text());
  });
  // Freeze only the browser calendar for these read-only journeys, not the API or its session clock.
  await setFixtureClock(page);
  await page.goto(base + "/login");
  const picker = page.getByRole("combobox", { name: "Theme", exact: true });
  await reach(page, picker);
  await page.emulateMedia({ colorScheme: "dark" });
  await page.locator("html.dark").waitFor();
  await page.emulateMedia({ colorScheme: "light" });
  await page.locator("html.light").waitFor();
  await picker.press(theme === "light" ? "Home" : "End");
  if (theme === "light") await picker.press("ArrowDown");
  await page.locator("html." + theme).waitFor();
  await page.reload();
  await page.locator("html." + theme).waitFor();
  assert.equal(await picker.inputValue(), theme);
  if (who === "employee1") {
    await inspect(page, theme + "-login");
    await reach(page, page.locator("#email"));
    await page.keyboard.press("Enter");
    await focused(page.locator("#email"));
    await inspect(page, theme + "-login-invalid", false);
  }
  await reach(page, page.locator("#email"));
  await page.keyboard.type(who + "@example.test");
  await page.keyboard.press("Tab");
  await page.keyboard.type(password);
  await page.keyboard.press("Tab");
  await page.keyboard.press("Space");
  assert.equal(await page.locator("#password").getAttribute("type"), "text");
  await page.keyboard.press("Space");
  await page.keyboard.press("Tab");
  if (who === "employee1") {
    await page.route("**/auth/login", route => route.fulfill({ status: 401 }), { times: 1 });
    await page.keyboard.press("Enter");
    await focused(page.getByText(/Incorrect email or password/));
    await reach(page, button(page, "Sign in"));
  }
  await page.keyboard.press("Enter");
  await page.locator("h2").first().waitFor();
  await page.getByText("Signed in successfully.").waitFor({ state: "hidden", timeout: 10000 });
  return page;
}

const button = (page, name) => page.getByRole("button", { name, exact: true });
/** Exercise native button activation rather than dispatching synthetic clicks. */
async function activate(page, name, reverse = false) {
  await reach(page, button(page, name), reverse);
  await page.keyboard.press("Enter");
}


/** Hold a real read until its loading message has been checked, then supply an empty snapshot. */
async function emptyRead(page, route, action, loading, empty, name) {
  let release;
  const gate = new Promise(resolve => { release = resolve; });
  await page.route(route, async request => {
    await gate;
    await request.fulfill({ json: [] });
  }, { times: 1 });
  try {
    await action();
    await page.getByText(loading).waitFor();
    await inspect(page, name + "-loading", false);
  } finally {
    release();
  }
  await page.getByText(empty).waitFor();
  await inspect(page, name + "-empty", false);
}

/** Authentication failure replaces protected content; retries must not lose keyboard focus. */
async function sessionRecovery(page, theme) {
  await page.route("**/auth/me", route => route.fulfill({ status: 503 }), { times: 2 });
  await page.reload();
  await activate(page, "Retry");
  const unavailable = page.getByText(/Could not verify your session/);
  await focused(unavailable);
  await inspect(page, theme + "-session-error", false);
  await activate(page, "Retry");
  await focused(page.getByRole("heading", { name: "Pending requests" }));
  await page.route("**/requests/pending", route => route.fulfill({ status: 401 }), { times: 1 });
  await activate(page, "Refresh");
  await focused(page.getByRole("heading", { name: "Sign in" }));
  await page.getByText(/session is no longer valid/).waitFor();
  assert.equal(await page.locator("li button").count(), 0);
}

/** Check both filter semantics and the position of keyboard focus after replacing a snapshot. */
async function manager(theme) {
  const page = await login(theme, "manager");
  const rows = page.locator("li button");
  await rows.first().waitFor();
  await inspect(page, theme + "-queue");
  await contrast(page.locator("[aria-pressed=true]"), theme + " active view");
  await reach(page, rows.first());
  await page.keyboard.press("Enter");
  await button(page, "Reject").waitFor();
  await inspect(page, theme + "-review");
  for (const action of ["Reject", "Approve"]) {
    await activate(page, action);
    const dialog = page.getByRole("alertdialog");
    const initial = action === "Reject" ? dialog.locator("textarea") : button(page, "Cancel");
    await focused(initial);
    await inspect(page, theme + "-" + action.toLowerCase());
    await page.keyboard.press("Shift+Tab");
    await focused(button(page, action === "Reject" ? "Confirm rejection" : "Confirm approval"));
    if (action === "Reject") {
      await page.keyboard.press("Enter");
      await focused(initial);
      await page.getByText("Enter a rejection reason.").waitFor();
      await inspect(page, theme + "-reason-invalid", false);
    }
    await page.keyboard.press("Escape");
    await focused(button(page, action));
  }
  await activate(page, "Decision history", true);
  const filter = page.getByRole("combobox", { name: "Outcome", exact: true });
  await filter.waitFor();
  await inspect(page, theme + "-history");
  await reach(page, filter);
  await filter.press("ArrowDown");
  assert.equal(await filter.inputValue(), "Approved");
  await filter.press("End");
  await contrast(filter, theme + " selected filter");
  await contrast(filter, theme + " filter focus", true);
  await activate(page, "Refresh", true);
  await filter.waitFor();
  assert.equal(await filter.inputValue(), "Rejected");
  await reach(page, rows.first());
  await page.keyboard.press("Enter");
  await page.getByRole("article").waitFor();
  assert.equal(await button(page, "Approve").count() + await button(page, "Reject").count(), 0);
  await inspect(page, theme + "-decision");
  await activate(page, "Back to history");
  await focused(filter);
  assert.equal(await filter.inputValue(), "Rejected");
  await page.route("**/requests/history", route => route.fulfill({ status: 503 }), { times: 1 });
  await activate(page, "Refresh", true);
  await page.getByText(/Could not load decision history/).waitFor();
  await inspect(page, theme + "-history-error", false);
  await activate(page, "Refresh");
  assert.equal(await filter.inputValue(), "Rejected");
  await emptyRead(page, "**/requests/history", () => activate(page, "Refresh"),
    "Loading decision history…", "No decisions yet", theme + "-history");
  await emptyRead(page, "**/requests/pending", () => activate(page, "Pending requests", true),
    "Loading pending requests…", "No pending requests", theme + "-pending");
  await sessionRecovery(page, theme);
  await page.context().close();
}

/** Real employee reads plus deliberately failed reads to exercise focus recovery. */
async function employee(theme) {
  const page = await login(theme, "employee1");
  const status = page.getByRole("combobox", { name: "Request status", exact: true });
  const year = page.getByRole("combobox", { name: "Leave balances for", exact: true });
  await reach(page, year);
  await year.press("End");
  await page.getByText("Annual leave · 2027").waitFor();
  await inspect(page, theme + "-employee");
  const fills = new Set();
  for (const outcome of ["Approved", "Rejected", "Pending", "Cancelled"]) {
    const badge = page.locator("li button").getByText(outcome, { exact: true }).first();
    if (!await badge.count()) continue;
    const fill = await contrast(badge, theme + " " + outcome);
    assert(!fills.has(fill), "Each outcome needs a distinct surface");
    fills.add(fill);
  }
  await contrast(page.getByText(/working days? available/).first(), theme + " balance");
  await reach(page, status);
  for (const choice of ["Pending", "Approved", "Rejected", "Cancelled"]) {
    await status.press("ArrowDown");
    assert.equal(await status.inputValue(), choice);
    assert.equal(await year.inputValue(), "2027");
    for (const text of await page.locator("li button").allTextContents()) assert(text.includes(choice));
  }
  await status.press("ArrowUp");
  await reach(page, page.locator("li button").first());
  await page.keyboard.press("Enter");
  await page.getByRole("article").waitFor();
  await inspect(page, theme + "-details");
  await activate(page, "My requests");
  assert.equal(await status.inputValue(), "Rejected");
  await reach(page, status);
  await status.press("Home");
  await status.press("ArrowDown");
  await reach(page, page.locator("li button").first());
  await page.keyboard.press("Enter");
  await activate(page, "Cancel request");
  await focused(button(page, "Keep request"));
  await inspect(page, theme + "-cancel");
  await page.keyboard.press("Escape");
  await focused(button(page, "Cancel request"));
  await activate(page, "My requests", true);
  await page.route("**/balances?*", route => route.fulfill({ status: 503 }), { times: 1 });
  await activate(page, "Refresh");
  await activate(page, "Retry balances");
  await page.getByText("Annual leave · 2027").waitFor();
  await focused(page.getByRole("group", { name: "Balances for 2027" }));
  await page.route("**/public-holidays?*", route => route.fulfill({ status: 503 }));
  await activate(page, "New request", true);
  await activate(page, "Submit request");
  const type = page.locator("#leaveTypeCode");
  await focused(type);
  await page.keyboard.press("Tab");
  await page.keyboard.press("ArrowRight");
  await page.getByText("Select a leave type.").waitFor();
  await inspect(page, theme + "-form-errors", false);
  await contrast(page.locator("#type-error"), theme + " validation");
  await activate(page, "Retry holidays");
  await page.getByText("Could not load public holidays.", { exact: false }).waitFor();
  const dates = page.locator("#dates");
  await focused(dates);
  await page.unroute("**/public-holidays?*");
  await activate(page, "Retry holidays");
  await focused(dates);
  await activate(page, "My requests");
  await activate(page, "New request");
  await reach(page, type);
  await type.press("ArrowDown");
  await reach(page, dates);
  await dates.press("Enter");
  const popup = page.getByRole("dialog");
  await popup.waitFor();
  const jan = page.getByRole("button", { name: /Tuesday, 5 January 2027/ });
  await popup.locator("[data-day]:focus").waitFor();
  if (!await jan.count()) await page.keyboard.press("PageDown");
  await page.getByRole("button", { name: /Monday, 4 January 2027/ }).click();
  assert(await popup.isVisible());
  await page.keyboard.press("ArrowRight");
  assert(await popup.isVisible());
  await page.keyboard.press("ArrowRight");
  await page.keyboard.press("Enter");
  assert(await popup.isVisible());
  await inspect(page, theme + "-full");
  const end = popup.locator("[data-range-end=true]");
  const fill = await contrast(end, theme + " range end");
  assert.notEqual(fill, await contrast(jan, theme + " range interior"));
  // The ghost variant once supplied a dark hover fill under a selected date's dark text.
  // Touch emulation disables the hover media query even when Playwright moves a mouse.
  const device = await page.context().newCDPSession(page);
  await device.send("Emulation.setTouchEmulationEnabled", { enabled: false });
  try {
    assert(await page.evaluate(() => matchMedia("(hover: hover)").matches));
    await end.hover();
    await page.waitForTimeout(300);
    assert.notEqual(await contrast(end, theme + " hovered range end"), fill);
  } finally {
    await device.send("Emulation.setTouchEmulationEnabled", { enabled: true });
    await device.detach();
  }
  // Guard elements must forward focus, not become a stop when tabbing past Done.
  await reach(page, button(page, "Done"));
  await page.keyboard.press("Tab");
  await focused(button(page, "Refresh availability"));
  await popup.waitFor({ state: "hidden" });
  await dates.press("Enter");
  await popup.locator("[data-day]:focus").waitFor();
  await activate(page, "Done");
  await focused(dates);
  await inspect(page, theme + "-form");
  await page.keyboard.press("Shift+Tab");
  await page.keyboard.press("ArrowRight");
  await dates.tap();
  await popup.waitFor();
  if (!await jan.count()) await popup.locator("nav button").last().tap();
  await jan.tap();
  assert(await popup.isVisible());
  await inspect(page, theme + "-half");
  // Disabled text is exempt from WCAG text contrast, but dates should remain legible.
  await contrast(popup.locator("[data-day]:disabled").first(), theme + " unavailable date");
  await contrast(jan, theme + " single selection");
  await page.keyboard.press("Escape");
  await focused(dates);
  await page.keyboard.press("Tab");
  await page.keyboard.press("Space");
  await page.keyboard.press("ArrowRight");
  assert(await page.getByLabel(/Afternoon/).isChecked());
  await activate(page, "My requests");
  await emptyRead(page, "**/employee/requests", () => activate(page, "Refresh"),
    "Loading leave data…", "No requests yet", theme + "-employee");
  await page.route("**/auth/logout", route => route.fulfill({ status: 503 }), { times: 1 });
  await activate(page, "Sign out", true);
  await focused(page.getByText(/Sign-out not confirmed/));
  await activate(page, "Sign out", true);
  await page.locator("#email").waitFor();
  assert.equal(await page.getByRole("combobox", { name: "Theme", exact: true }).inputValue(), theme);
  await page.context().close();
}

try {
  for (const theme of ["light", "dark"]) {
    await manager(theme);
    await employee(theme);
  }
} finally {
  await browser.close();
  console.log(JSON.stringify({ scans, count: problems.length, problems: problems.slice(0, 6) }));
}
assert.equal(problems.length, 0);
