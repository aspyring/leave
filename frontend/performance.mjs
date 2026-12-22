/**
 * Local production-stack exercise for QA43. Load fixture.sql first. Run once on the
 * disposable performance ports only. Never log credentials, cookies or response bodies.
 */
import assert from "node:assert/strict";
import { setTimeout as wait } from "node:timers/promises";
import { chromium } from "playwright";

const origin = "http://localhost:13201";
const api = "http://localhost:18201/api/";
const password = process.env.QA20_PASSWORD;
assert(password, "Supply the isolated performance password.");
const employee = "employee/requests";
const manager = "manager/requests";
const browser = await chromium.launch();
const samples = {};
const statuses = {};
const browserStatuses = {};
let measuring = false;

/** Keep raw durations in memory for nearest-rank quantiles; count failed calls too. */
function record(key, start) {
  (samples[key] ??= []).push(performance.now() - start);
}

/** Each virtual user owns a separate cookie jar shared with their own browser, if sampled. */
async function signIn(name) {
  const context = await browser.newContext();
  const headers = { Origin: origin, "X-CSRF-Protection": "1" };
  const login = await context.request.post(api + "auth/login", {
    headers, data: { email: name + "@example.test", password },
  });
  assert.equal(login.status(), 200);
  const { id } = await login.json();
  const page = await context.newPage();
  page.setDefaultTimeout(10000);
  page.on("response", response => {
    if (!measuring || !response.url().startsWith(api)) return;
    const code = response.status();
    browserStatuses[code] = (browserStatuses[code] ?? 0) + 1;
  });
  page.on("requestfailed", request => {
    if (measuring && request.url().startsWith(api)) browserStatuses.failed = (browserStatuses.failed ?? 0) + 1;
  });

  /** Include HTTP client overhead through body receipt, but not JSON decoding or pacing. */
  async function call(key, path, data) {
    const start = performance.now();
    const result = await context.request.fetch(api + path, { headers, method: data ? "POST" : "GET", data });
    const body = await result.body();
    if (measuring) {
      record(key, start);
      record("all", start);
      statuses[result.status()] = (statuses[result.status()] ?? 0) + 1;
    }
    const status = result.status();
    await result.dispose();
    assert.equal(status, key === "submit" ? 201 : 200, key + " returned " + status);
    return JSON.parse(body.toString());
  }
  return { id, page, call };
}

/** Time a real navigation, including any in-dashboard click, until the target data is usable. */
async function view(page, target) {
  const personal = target === "employee" || target === "form";
  const start = performance.now();
  await page.goto(origin + (personal ? "/employee" : "/manager"), { waitUntil: "domcontentloaded" });
  await page.locator("li button").first().waitFor();
  if (target === "history") {
    await page.getByRole("button", { name: "Decision history" }).click();
    await page.getByText(/Newest first/).waitFor();
  }
  if (target === "form") {
    await page.getByRole("button", { name: "New request" }).click();
    await page.locator("#dates").waitFor();
    await page.getByText(/Loading bookings|Loading public holidays/).first().waitFor({ state: "hidden" });
  }
  if (personal) await page.getByText(/working days? available/).first().waitFor();
  if (measuring) record("page:" + target, start);
}

/** Use absolute offsets so that browser samples do not accumulate drift across a round. */
async function until(time) {
  await wait(Math.max(0, time - performance.now()));
}

/** Rotate cancellation and decision ownership. No two workers target the same Pending row. */
async function run(users, queues, dates, rounds) {
  const start = performance.now();
  for (let r = 0; r < rounds; r++) {
    const base = start + r * 30000;
    const tickets = queues.map(q => measuring ? q.shift() : q[0]);
    await Promise.all(users.map(async ({ page, call }, i) => {
      const personal = i < 8;
      const slots = personal ? 12 : 27;
      for (let j = 0; j < slots; j++) {
        await until(base + j * 30000 / slots);
        if (personal) {
          const ticket = tickets[i];
          if (measuring && j === 11) {
            const date = dates[r];
            queues[i].push(await call("submit", employee, {
              leaveTypeCode: "Annual", startDate: date, endDate: date, dayPart: "Morning",
            }));
          } else if (measuring && j === 0 && (i - r + 24) % 8 < 2) {
            await call("cancel", employee + "/" + ticket.id + "/cancel", { reviewedVersion: ticket.version });
          } else if (j % 4 === 1) {
            await call("detail", employee + "/" + ticket.id);
          } else if (j === 2 || j === 6) {
            await call("balances", "employee/balances?year=2027");
          } else if (j === 3 || j === 7) {
            await call("holidays", "employee/public-holidays?year=2027");
          } else await call("list", employee);
        } else if (measuring && j % 9 === 2) {
          const k = Math.floor(j / 9) * 2 + i - 8;
          const ticket = tickets[(r + 2 + k) % 8];
          const approve = (r + k) % 2 === 0;
          const action = approve ? "approve" : "reject";
          const data = { reviewedVersion: ticket.version };
          if (!approve) data.reason = "Synthetic cover requirement";
          await call(action, manager + "/" + ticket.id + "/" + action, data);
        } else {
          const list = j % 2 ? "history" : "pending";
          await call(list, manager + "/" + list);
        }
        // Six page samples per round from two of the ten sessions, never extra users.
        if ((i === 0 || i === 8) && j % (slots / 3) === 0) {
          const alternate = (r + j / (slots / 3)) % 2;
          await view(page, personal ? (alternate ? "form" : "employee") : (alternate ? "history" : "queue"));
        }
      }
    }));
  }
  await until(start + rounds * 30000);
  return (performance.now() - start) / 1000;
}

/** Summarise exact counts and retain the slowest observation for each group. */
function summary(values) {
  values.sort((a, b) => a - b);
  const rank = p => Number(values[Math.ceil(values.length * p) - 1].toFixed(2));
  return { count: values.length, p50: rank(0.5), p95: rank(0.95), max: rank(1) };
}

try {
  const users = await Promise.all([...Array.from({ length: 8 }, (_, i) => "employee" + (i + 1)),
    "manager", "manager2"].map(signIn));
  assert.equal(new Set(users.map(u => u.id)).size, 10);
  const queues = await Promise.all(users.slice(0, 8).map(async u => {
    const rows = await u.call("list", employee);
    assert.equal(rows.length, 125);
    const pending = rows.filter(row => row.status === "Pending");
    assert.equal(pending.length, 8);
    return pending;
  }));
  // October 2027 has twenty weekdays before the seeded holiday on the 29th.
  const dates = Array.from({ length: 28 }, (_, i) => new Date(Date.UTC(2027, 9, i + 1)))
    .filter(d => ![0, 6].includes(d.getUTCDay())).map(d => d.toISOString().slice(0, 10));
  assert.equal(dates.length, 20);
  assert(dates[0] > new Date(Date.now() + 4 * 3600000).toISOString().slice(0, 10));
  console.log("Read-only warm-up", new Date(), browser.version());
  await run(users, queues, dates, 2);
  console.log("Measured start", new Date());
  measuring = true;
  const seconds = await run(users, queues, dates, 20);
  console.log("Measured end", new Date(), seconds, "seconds", samples.all.length / seconds, "direct calls/s");
} finally {
  console.log({ statuses, browserStatuses });
  console.table(Object.fromEntries(Object.entries(samples).map(([key, values]) => [key, summary(values)])));
  await browser.close();
}
