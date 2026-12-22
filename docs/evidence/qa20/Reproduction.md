# Final regression procedures

[Assessment report](../../../README.md) · Run commands from the repository root unless stated otherwise.

These are the procedures used on 22 December 2026. See the [results](../../../README.md#qa20-final) before reusing the dated fixtures.

## Browser runs

The agent ran the [journey](../../../frontend/journeys.mjs) before the [accessibility script](../../../frontend/accessibility.mjs) on each fresh installation. For the corrected run, use the [browser setup](../Accessibility.md#running-the-accessibility-regression) with the secondary ports below. Before sign-in, confirm zero requests and a fresh sequence, then set the second synthetic employee's display name to 120 capital Zs as in the [original fixture](../Accessibility.md#audit19-results). Run `node journeys.mjs --secondary` followed by `node accessibility.mjs --secondary` from the frontend. Omit the flag on the original isolated ports. Do not pre-create the accessibility records: the journey creates them.

For the secondary run, replace the three bindings in the browser setup with `127.0.0.1:13211:3000`, `127.0.0.1:18211:8080` and `127.0.0.1:18212:8025`. Set `FRONTEND_ORIGIN=http://localhost:13211` and `NEXT_PUBLIC_API_BASE_URL=http://localhost:18211` before building. In the new disposable database only, run `UPDATE users SET display_name = repeat('Z', 120) WHERE email = 'employee2@example.test';` and check that exactly one row changed.

The [shared browser clock](../../../frontend/fixture-clock.mjs) introduced in `d0862c0` anchors the calendar three days before Christmas in the first supported year. Freezing before loading the Los Angeles picker initially opened November instead of December, before any writes. Loading the zoned calendar first fixed the harness. Advancing the mounted form to 20:00 UTC invalidated 22 December. The API still uses its real clock: for the January writes and the insufficient-balance probe the business date must be **no later than 4 January 2027**. Once past that window, reproduce this historical fixture in a dedicated time-controlled test environment, not by changing the development machine or production policy. The December lifecycle probes in the [results](../../../README.md#q20-persist) used 22 December 2026. This is not a rolling entitlement window.

## Performance fixture and timing

**Reproduce.** Use a new empty project, an explicit environment file outside tracked source, and new independent synthetic values for `DEMO_ACCOUNT_PASSWORD`, `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY`. Set `POSTGRES_USER=qa20`, `POSTGRES_DB=perf`, `FRONTEND_ORIGIN=http://localhost:13201`, `NEXT_PUBLIC_API_BASE_URL=http://localhost:18201` and set `DECISION_EMAIL_ENABLED=true`. Ensure the shell does not override those values. Set `QA20_PASSWORD` in the test process to the same isolated demo password. Use the [browser prerequisites](../Accessibility.md#running-the-accessibility-regression) and [port override](performance.yaml). Check free ports, labels, project-specific volumes and resolved bindings before startup. Never print the complete resolved environment.

```powershell
# From the repository root, with QA20_ENV pointing to the isolated environment file.
$stack = @('compose', '--env-file', $env:QA20_ENV, '-f', 'compose.yaml',
  '-f', 'docs/evidence/qa20/performance.yaml', '-p', ('leave20perf-' + [guid]::NewGuid().ToString('N')))
$psql = @('exec', '-T', 'db', 'psql', '-XqAt', '-v', 'ON_ERROR_STOP=1', '-U', 'qa20', '-d', 'perf')
docker @stack up -d --build
# Wait for API readiness, the three demo users and eight initial balances.
Get-Content -Raw docs/evidence/qa20/fixture.sql | docker @stack @psql
Get-Content -Raw docs/evidence/qa20/check.sql | docker @stack @psql
# Stop if any step failed, the counts differ or any discrepancy is non-zero.
node frontend/performance.mjs
Get-Content -Raw docs/evidence/qa20/check.sql | docker @stack @psql
docker @stack down
```

The [fixture](fixture.sql) uses the isolated demo verifier for additional synthetic accounts and inserts 125 requests per employee, on eligible dates. It neither disables constraints nor repairs existing history. Before the run SQL found eight employees, two managers, 32 matching balances and **1,000 requests** (64 Pending, 64 Approved, 440 Rejected, 432 Cancelled). No fixture date fell on a weekend or seeded holiday. The 20 new half days per employee use 1–28 October 2027 weekdays, so repeat before October 2027 or use an isolated historical clock. Use a new fixture for every run.

The [harness](../../../frontend/performance.mjs), retained in local commit `3d159b4`, signed in ten distinct users with independent cookie jars. A **60-second read-only warm-up** left all 1,000 rows intact. The measured run on `leave20perf-2211` lasted ten minutes from 10:49:19 to 10:59:19 Mauritius time. In each of 20 rounds the eight employees each issued 12 direct operations and the two managers each issued 27. All ten workers ran concurrently, with scheduled offsets, not ten continuously outstanding requests. Each round assigned eight distinct Pending records to two cancellations and six decisions. One employee and one manager also drove the browser in their own sessions. There were no extra authenticated users.

The direct timer includes client and loopback time through response body receipt, excluding JSON decoding and pacing. The aggregate is over individual direct samples, not an average of endpoint percentiles. Page times run from navigation through the relevant populated view, including the in-app click for the form or history. The form waits for the date control, bookings and holiday loading indicators to clear and for a balance to appear. These are usable-view checks, not paint metrics. Reported percentiles use nearest rank. The [results table](../../../README.md#q20-performance) reports milliseconds.

## Functional test environments

The agent used fresh synthetic credentials and separate Docker projects `leave20qa-2210` (13191/18191/18192) and `leave20final-2210` (13211/18211/18212). The second stack allowed the first browser session to age naturally. Each used an explicit environment file, replaced rather than appended loopback bindings, a separate network and separate database and inbox volumes. The frontend and API used localhost; Mailpit used 127.0.0.1. The agent checked resolved origins and published ports without printing credentials. Neither PostgreSQL nor SMTP was published. After the last observation for each project, the agent verified its Compose labels and resources before removing only the disposable stacks, their project images, networks, volumes and synthetic environment files. Final label checks found no containers, volumes or networks for either functional project or either [load project](../../../README.md#q20-performance). No development database or inbox was used.
