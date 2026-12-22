# API and browser verification by issue

[Assessment report](../../README.md) · Run commands from the repository root unless stated otherwise.

**Reading the earlier evidence.** The following sections describe individual implementation stages. Their exclusions and outstanding actions refer to the revision tested. They are not additional candidate sign-offs, and their test counts are not cumulative.

## Issue [#7](https://github.com/aspyring/leave/issues/7) database verification

Verified locally on PostgreSQL 18.7 using an isolated Compose project and alternate loopback ports. These checks cover the database part of [NFR-01](../../README.md#nfr-01)–[NFR-03](../../README.md#nfr-03), [D23](../../README.md#d23), and [D37](../../README.md#d37)–[D39](../../README.md#d39). They do not verify leave workflows or sign-in.

| Check | Result |
|---|---|
| Locked backend restore/build and EF model drift | The build passed without warnings; `migrations has-pending-model-changes` found no difference between the model and the migration snapshot. |
| Schema integrity | The agent ran the migration script twice with `psql` to check that repeating it did not reapply the changes. A rolled-back SQL fixture verified the version default, valid half-day and rejected records, and rejection of invalid dates/duration, inconsistent decision fields, invalid versions, duplicate emails, unknown types and referenced-manager deletion. |
| Startup ([QA26](../../README.md#qa26), persistence subset) | Both Compose images built and both fresh-volume runs seeded successfully, including the [clean checkout](Setup.md#clean-checkout-verification). |
| Non-destructive rerun ([QA9](../../README.md#qa9), [QA27](../../README.md#qa27)) | Inserted one rejected fixture via SQL, changed an existing account name and type label, and ran `docker compose down` then `docker compose up -d --wait --wait-timeout 120` without deleting volumes. Compared all user, type, request and migration history rows before and after; they were unchanged, including decision metadata and password hashes. |

---

## Issue [#8](https://github.com/aspyring/leave/issues/8) authentication verification

Verified 2026-12-18 (Mauritius) at implementation commit [`8a63f5c`](https://github.com/aspyring/leave/commit/8a63f5c). The planned UI and leave workflow verification is separate.

| Check | Result |
|---|---|
| Locked restore, Release suite and model drift ([QA33](../../README.md#qa33), [QA41](../../README.md#qa41)) | **42 passed, 0 failed, 0 skipped** using xUnit, WebApplicationFactory and PostgreSQL 18.7 Testcontainers. No EF model drift. |
| Auth and policy tests ([QA6](../../README.md#qa6), [QA10](../../README.md#qa10), [QA28](../../README.md#qa28)) | All seeded roles, generic failures, legacy rehash, anonymous 401 and wrong-role 403 passed. Role tests use test-host-only routes; these do not pass [QA4](../../README.md#qa4) or [QA11](../../README.md#qa11) on real leave operations. |
| Security integration ([QA34](../../README.md#qa34), [QA35](../../README.md#qa35), [QA45](../../README.md#qa45)) | Validated cookie-only transport, exact expiry, bad JWT rejection, secure production-mode cookie and HTTP refusal, disabled production demo seed, CSRF rejection without state changes, safe ProblemDetails and correlated log output without fixture secrets. HTTPS was simulated by the test host, not a deployed TLS connection. |
| Local Compose and direct API ([QA26](../../README.md#qa26), [QA27](../../README.md#qa27), [QA34](../../README.md#qa34)) | Built API and frontend, started fresh PostgreSQL using alternate loopback ports with no database host binding, exercised login/me/logout for all three accounts and both preflight origins, inspected cookie flags and Docker logs, and confirmed account IDs and hashes persisted across a database/API stop and restart. Container SDK 10.0.405 and ASP.NET Core 10.0.16; patched the JWT dependency's [cryptography advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). |
| Clean clone ([QA26](../../README.md#qa26)) | Copied the example configuration, generated fresh secrets, built and started the three services on separate alternate loopback ports with a new volume, and passed database health, manager login and logout. The existing default-port stack was left untouched. |
| Browser transport ([QA34](../../README.md#qa34), [QA35](../../README.md#qa35)) | Existing health button worked. From the running frontend origin, direct browser fetch logged in an employee, exposed safe fields but not Set-Cookie, retained identity after reload, rejected logout without the header without losing the session, then logged out with the header and returned 401. This was a browser transport check, not the future login or protected-route UI. |

After [#8](https://github.com/aspyring/leave/issues/8), the [employee](#issue-9-employee-request-verification) and [manager](#issue-10-manager-endpoint-verification) APIs were verified. Browser sessions are covered by [#12 evidence](#issue-12-frontend-authentication-verification) and employee views by [#13 evidence](#issue-13-employee-frontend-verification); see [#14 evidence](#issue-14-manager-frontend-verification) for the complete browser journeys. Deployed HTTPS remains untested.

## Issue [#9](https://github.com/aspyring/leave/issues/9) employee request verification

Verified **2026-12-18 (Mauritius)** on implementation commit [`68ec996`](https://github.com/aspyring/leave/commit/68ec996). See [#9](https://github.com/aspyring/leave/issues/9), [API contract and manual steps](../API.md#employee-requests-api), and implementation commits [`f30b20d`](https://github.com/aspyring/leave/commit/f30b20d) (calculation), [`c6f1c2b`](https://github.com/aspyring/leave/commit/c6f1c2b) (reads), [`bad5330`](https://github.com/aspyring/leave/commit/bad5330) (submission), [`e38526b`](https://github.com/aspyring/leave/commit/e38526b) (locking tests) and [`68ec996`](https://github.com/aspyring/leave/commit/68ec996) (security tests).

| Verification | Observed result |
|---|---|
| Locked restore, Release build and full suite ([QA33](../../README.md#qa33), [QA41](../../README.md#qa41)) | Fresh pre-change baseline: **42 passed**. Final `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release`: **107 passed, 0 failed, 0 skipped**, using PostgreSQL 18.7 Testcontainers for API tests. Release build had zero warnings/errors. EF model-drift command reported no model changes. |
| Concurrent requests and rollback ([QA39](../../README.md#qa39), [K4.1](../../README.md#k4-1)) | Five focused runs of five tests passed. PostgreSQL wait chains showed queued writers; overlapping submissions across leave types had one success. Compatible requests succeeded; separate employees were not blocked by one another's row locks. Forced lock timeout and injected write failure returned 500, left no partial row and allowed a subsequent submission. |
| Manual isolated Compose API and database ([QA1](../../README.md#qa1), [QA5](../../README.md#qa5), [QA9](../../README.md#qa9), [QA11](../../README.md#qa11), [QA18](../../README.md#qa18), [QA35](../../README.md#qa35), [QA45](../../README.md#qa45)) | Built the stack on loopback ports 13900/13901, using a separate PostgreSQL volume and no database host port. Health, login, annual/sick submission, own list/detail, role/ownership denial, validation, overlap, CORS, CSRF, logout, and trace-correlated logs matched expectations. Database snapshots showed only the two successful inserts for the completed run. Rows and owner detail were unchanged through down/up without volume removal and re-login. This verified direct API calls and the existing placeholder's availability, not leave UI or a new clean checkout. |

No runtime defect was observed in the final verification. The 409 overlap is distinct from timeout/other 500 failures. Frontend and manager workflows, cancellation, decision writes, balances, holidays, edits and half days were not exercised. Fixture outcomes verify reads and overlap predicates only.

## Issue [#10](https://github.com/aspyring/leave/issues/10) manager endpoint verification

**2026-12-18 (Mauritius)** - [#10](https://github.com/aspyring/leave/issues/10), [contracts and manual steps](../API.md#manager-requests-api). Base [`10144d0`](https://github.com/aspyring/leave/commit/10144d0) (merged [#9](https://github.com/aspyring/leave/issues/9)); queue [`e8bbe1d`](https://github.com/aspyring/leave/commit/e8bbe1d), decisions [`c47eba8`](https://github.com/aspyring/leave/commit/c47eba8), concurrency [`5e1b77b`](https://github.com/aspyring/leave/commit/5e1b77b), safe logging [`a27f60c`](https://github.com/aspyring/leave/commit/a27f60c), security tests [`d821f6e`](https://github.com/aspyring/leave/commit/d821f6e). No migration, seed or package changes.

| Check | Observed result |
|---|---|
| Automated regression ([QA33](../../README.md#qa33)) | Fresh baseline: 107 passed. At [`d821f6e`](https://github.com/aspyring/leave/commit/d821f6e), locked restores and API/test Release builds on SDK 10.0.404 succeeded with zero warnings/errors. `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release`: **140 passed, 0 failed, 0 skipped** (PostgreSQL 18.7 Testcontainers for integration). EF model check reported no changes. |
| Concurrency ([QA8](../../README.md#qa8), [QA17](../../README.md#qa17), [QA24](../../README.md#qa24), [QA29](../../README.md#qa29), [QA39](../../README.md#qa39)) | Five consecutive runs of all 16 employee and manager concurrency cases passed. Repeat the test command with `--filter "FullyQualifiedName~LeaveConcurrencyTests"`. [Manager tests](../../backend.tests/ManagerLeaveConcurrencyTests.cs) observed PostgreSQL wait chains, two distinct manager sessions and independent scopes. Approve/approve, approve/reject and reject/reject each produced one 200 and one 409. A changed Pending version blocked both after waiting and during EF save. Same-employee submissions saw the preceding commit; another employee could proceed. |
| Failure and security ([QA4](../../README.md#qa4), [QA6](../../README.md#qa6), [QA13](../../README.md#qa13), [QA34](../../README.md#qa34), [QA35](../../README.md#qa35), [QA45](../../README.md#qa45)) | Three-second lock timeout, forced update error and suppressed update returned 500, not 409. No partial decision was stored and a new call succeeded after the lock was released. The [security tests](../../backend.tests/ManagerLeaveSecurityTests.cs) checked roles, expired/invalid cookies, CSRF, CORS, overposting and safe logging. A dummy provider exception exposed a reason in EF logs during development ([B4](../../README.md#b4)); the strengthened test passed after the fix. |
| Direct API + PostgreSQL ([QA2](../../README.md#qa2), [QA3](../../README.md#qa3), [QA4](../../README.md#qa4), [QA5](../../README.md#qa5), [QA6](../../README.md#qa6), [QA8](../../README.md#qa8), [QA9](../../README.md#qa9), [QA12](../../README.md#qa12), [QA13](../../README.md#qa13), [QA14](../../README.md#qa14), [QA35](../../README.md#qa35), [QA45](../../README.md#qa45)) | Built the API at [`a27f60c`](https://github.com/aspyring/leave/commit/a27f60c) in isolated Compose project `leave-issue10-qa`, loopback 13910/13911, private database, separate volume. Direct Node HTTP calls and in-container psql checked Employee 1 annual leave (11–13 Jan 2027) and Employee 2 sick leave (14–15 Jan). Both appeared in the queue. Role, CSRF, invalid reason, overpost, absent ID and stale-version checks left both rows unchanged. Approval and rejection each stored version 2 with correct manager, timestamp and reason semantics. Queue emptied, repeats returned 409, and each owner retrieved only their own outcome. Logs included the conflict trace without test credentials, cookies or reasons. |
| Restart ([QA9](../../README.md#qa9)) | After `docker compose down` then `up -d` using the same overrides and volume, full decision rows matched the earlier snapshot and fresh employee sessions returned identical lists/details. The isolated stack was stopped without deleting its volume. |

These were backend and direct HTTP checks, not a new clean checkout or browser journey. For later UI confirmation, stale-review prompts and local timestamp checks, see [#14 evidence](#issue-14-manager-frontend-verification). See [#16](#issue-16-decision-metadata-verification) for the later outcome check. No cancellation, editing, balance or history endpoint was exercised.

## Issue [#12](https://github.com/aspyring/leave/issues/12) frontend authentication verification

2026-12-18 (Mauritius), base [`fee997b`](https://github.com/aspyring/leave/commit/fee997b); API client [`169845e`](https://github.com/aspyring/leave/commit/169845e), Context [`ba7984e`](https://github.com/aspyring/leave/commit/ba7984e), routes/form [`103465c`](https://github.com/aspyring/leave/commit/103465c), retest [`801997a`](https://github.com/aspyring/leave/commit/801997a). Isolated Compose project `leave-issue12-qa`, production Next.js on localhost:13212, ASP.NET Core on localhost:18212, new private PostgreSQL 18.7 volume, dummy users. Used the alternate-port setup described under [employee requests](../API.md#employee-requests-api) and separate Playwright Chromium 149 contexts. No committed browser suite ([D33](../../README.md#d33)).

**Sign-in and routing.** Both protected routes redirected guests to login. An incorrect password returned a generic 401, left an error visible and did not start a session. Employees 1 and 2 reached their respective employee dashboards and the manager reached the manager dashboard. Each user retained the correct identity after refresh. Visiting login or the other role’s route returned them to their own dashboard. After signing out, none could reopen it anonymously. This check did not exercise dashboard actions.

*Related records:* [FR-01](../../README.md#fr-01), [UC-01](../../README.md#uc-01), [UC-02](../../README.md#uc-02), [F1](../../README.md#f1), [F7](../../README.md#f7); [QA6](../../README.md#qa6), [QA10](../../README.md#qa10), [QA46](../../README.md#qa46)

**Cookie lifecycle.** The browser sent credentials directly to the API without forwarding. When the identity check was delayed, only the session-checking message appeared. Login and `/me` both returned 200. Logout returned 204 and removed the cookie; `/me` then returned 401. The localhost cookie was HttpOnly, SameSite=Lax, restricted to `/api` and non-Secure for local HTTP. Responses specified `no-store`.

Reloading with an invalid cookie returned the user to login. Removing the cookie and accelerating the browser’s periodic check produced a session-loss explanation, as did signing out without a cookie. The API suite checked exact JWT expiry rather than waiting an hour in Chromium.

*Related records:* [NFR-01](../../README.md#nfr-01), [NFR-04](../../README.md#nfr-04), [QA34](../../README.md#qa34), [QA42](../../README.md#qa42)

**Origin and header checks.** The trusted OPTIONS request returned 204 and allowed credentials, the exact origin and the required header. The API did not grant CORS access to a different port. Browser sign-in and sign-out sent `X-CSRF-Protection: 1`. Direct login returned 403 without the header or with a missing, null or mismatched origin. Browser sign-out with a missing or incorrect header returned 403 and left the session valid.

*Related records:* [QA35](../../README.md#qa35)

**Keyboard and form behaviour.** Empty fields and malformed email addresses prevented submission. The UI displayed inline errors and focused the first invalid field. The agent checked visible focus and used Tab and Enter to reach the inputs, password visibility control, submit button and sign-out. The login page fitted widths of 1440, 768 and 360 px without horizontal overflow. A delayed login showed progress and repeated Enter presses sent one POST. A delayed sign-out disabled its button. Both actions displayed success messages.

*Related records:* [NFR-06](../../README.md#nfr-06), [QA30](../../README.md#qa30), [QA44](../../README.md#qa44), [QA47](../../README.md#qa47)

**Failure recovery.** The UI distinguished interrupted connections from incorrect credentials. A failed initial session check hid protected content and retrying worked. The UI did not claim success after a real CSRF refusal, an interrupted logout, a simulated 500 or a simulated 204 that did not delete the cookie. Retrying succeeded. Simulating a blocked cookie prevented login confirmation. Local and session storage were empty in the contexts checked. The agent found no demo password or JWT pattern in the monitored console, URLs or frontend and API container logs.

*Related records:* [NFR-12](../../README.md#nfr-12), [QA45](../../README.md#qa45)

**Regression.** [Test commands](../../README.md#tests): locked test restore and Release suite **140 passed, 0 failed, 0 skipped**. Node 24.13.0: lint with zero warnings, strict type check and Next.js 16.5.3 production build passed. Both Compose images built.

*Related records:* [QA33](../../README.md#qa33), [QA41](../../README.md#qa41)

[D11](../../README.md#d11)–[D16](../../README.md#d16), [D24](../../README.md#d24), [D25](../../README.md#d25), [D28](../../README.md#d28), [D29](../../README.md#d29), [D30](../../README.md#d30), [D31](../../README.md#d31) and [D46](../../README.md#d46)–[D49](../../README.md#d49) remain unchanged. Context keeps only safe identity and UI state. A visible signed-in tab rechecks every minute and when it becomes visible; displayed identity can lag expiry or another tab’s logout until revalidation. A 401 on the first page load cannot distinguish a new visitor from someone whose session expired. Kestrel’s HTTP Date and cookie Expires differed by 3,600 or 3,601 seconds in browser samples; the API boundary test checks the shared cookie/JWT expiry against issuance, not HTTP Date. This run did not test a deployed Transport Layer Security (TLS) connection, repeat the clean clone, audit all accessibility criteria or exercise the leave screens.

---

## Issue [#13](https://github.com/aspyring/leave/issues/13) employee frontend verification

2026-12-18, base [`c488240`](https://github.com/aspyring/leave/commit/c488240); client [`ddfc7c3`](https://github.com/aspyring/leave/commit/ddfc7c3), dashboard/detail [`a38c60f`](https://github.com/aspyring/leave/commit/a38c60f), form [`06d61e3`](https://github.com/aspyring/leave/commit/06d61e3), retests [`27d320f`](https://github.com/aspyring/leave/commit/27d320f). Isolated Compose project `leave-issue13-qa`, localhost 13213/18213, separate PostgreSQL volume, dummy accounts. Playwright automation against production Next.js in headless Chrome (America/Los_Angeles). No human manual run, manager UI end-to-end pass, or full WCAG claim.

**Request submission.** Starting with an empty list, the agent submitted Annual leave for 8–11 January 2027 and Sick leave for 12 January. Both were saved as Pending. The refreshed list showed two working days and one working day respectively. The agent checked the exact POST fields and CSRF header. A delayed request disabled submission and repeated Enter presses sent no extra POST.

*Related records:* [FR-02](../../README.md#fr-02), [UC-03](../../README.md#uc-03), [F2](../../README.md#f2), [R3](../../README.md#r3) (type), [R8](../../README.md#r8); [QA1](../../README.md#qa1), [QA35](../../README.md#qa35), [QA47](../../README.md#qa47)

**Ownership and saved outcomes.** Employee 2 began empty and saved an overlapping date independently. Manager redirected from employee URL; manager API approved `#1` and rejected `#2`. After logout and fresh login the owner saw only their two records, with matching detail status, reason, manager ID 3 and decision time (10:45 UTC → 14:45 Mauritius). Cancelled text checked separately with an intercepted response, not a cancellation. [List](employee-requests.png) · [Decision](employee-decision.png)

*Related records:* [FR-03](../../README.md#fr-03), [FR-05](../../README.md#fr-05) display, [UC-04](../../README.md#uc-04), [F4](../../README.md#f4), [R14](../../README.md#r14), [R15](../../README.md#r15), [D39](../../README.md#d39); [QA2](../../README.md#qa2), [QA3](../../README.md#qa3), [QA5](../../README.md#qa5), [QA11](../../README.md#qa11), [QA14](../../README.md#qa14)

**Date validation.** Missing, reversed, past and cross-year dates prevented submission. For a weekend-only range, the UI displayed the field error from the API (400). Overlaps with Pending and Approved requests produced conflict guidance (409). With the browser clock set to 4 January 2027 at 20:30 UTC, the UI blocked 4 January and sent 5 January to the intercepted POST. The server clock was not frozen for this run. Leave dates did not shift.

*Related records:* [FR-07](../../README.md#fr-07), [NFR-07](../../README.md#nfr-07), [R5](../../README.md#r5), [R6](../../README.md#r6), [R16](../../README.md#r16), [R17](../../README.md#r17), [R20](../../README.md#r20), [D19](../../README.md#d19), [D20](../../README.md#d20), [D23](../../README.md#d23), [D41](../../README.md#d41), [D43](../../README.md#d43); [QA7](../../README.md#qa7), [QA16](../../README.md#qa16), [QA17](../../README.md#qa17), [QA18](../../README.md#qa18), [QA36](../../README.md#qa36), [QA37](../../README.md#qa37), [QA40](../../README.md#qa40)

**Navigation and recovery.** The agent checked the loading state, focus on the first invalid field, Tab and Enter navigation and visible outlines. The sampled widths of 360, 768 and 1280 px showed no horizontal overflow. Refresh recovered after an interrupted GET. An interrupted POST and a simulated 500 left a warning visible and prevented resubmission. When the agent discarded an actual 201 response, the saved request appeared in the list without a second submission. Removing the cookie produced real 401 responses for GET and POST with a sign-in explanation. The API tests covered exact expiry.

*Related records:* [NFR-01](../../README.md#nfr-01), [NFR-04](../../README.md#nfr-04), [NFR-06](../../README.md#nfr-06), [NFR-12](../../README.md#nfr-12), [D12](../../README.md#d12), [D13](../../README.md#d13), [D14](../../README.md#d14), [D15](../../README.md#d15), [D16](../../README.md#d16), [D25](../../README.md#d25), [D28](../../README.md#d28), [D29](../../README.md#d29), [D30](../../README.md#d30), [D31](../../README.md#d31), [D46](../../README.md#d46), [D47](../../README.md#d47), [D48](../../README.md#d48), [D49](../../README.md#d49); [QA30](../../README.md#qa30), [QA34](../../README.md#qa34), [QA44](../../README.md#qa44), [QA45](../../README.md#qa45), [QA46](../../README.md#qa46), [QA47](../../README.md#qa47)

**Diagnostics and regression.** Local and session storage were empty. The agent found no demo password or JWT patterns in the monitored console or container logs. After the icon fix, only the expected HTTP failures from negative tests appeared. [Test commands](../../README.md#tests): lint (zero warnings), strict type check, production and Compose builds passed. There was no frontend test script at this stage. The browser checks used a temporary script. Release backend suite: 140 passed, none failed or skipped.

*Related records:* [QA33](../../README.md#qa33), [QA41](../../README.md#qa41), [QA45](../../README.md#qa45)

## Issue [#14](https://github.com/aspyring/leave/issues/14) manager frontend verification

**18 Dec 2026, Mauritius.** Base [`61ba231`](https://github.com/aspyring/leave/commit/61ba231); contracts [`e08b0a1`](https://github.com/aspyring/leave/commit/e08b0a1), queue/detail [`4fb5e28`](https://github.com/aspyring/leave/commit/4fb5e28), both dialogs and recovery [`0b2b980`](https://github.com/aspyring/leave/commit/0b2b980), accessibility fix and retest [`0b5a689`](https://github.com/aspyring/leave/commit/0b5a689). Temporary Playwright harness, headless Chrome (America/Los_Angeles), production Next.js, isolated Compose project `leave-issue14-qa`, loopback 13214/18214 and private PostgreSQL volume. dummy users only; a second manager (ID 4) was added only to this test database. **Automated browser and database observations, not candidate manual QA.** [Manual steps](../../README.md#try-both-browser-workflows).

**Role boundaries.** Both roles landed on their own dashboard even via the other URL. Employee redirect made no manager API read. [Queue](manager-queue.png) showed both employees and IDs in API order, with type, ISO dates, saved duration and Pending text. Users signed out between roles.

*Related records:* [FR-01](../../README.md#fr-01), [FR-02](../../README.md#fr-02), [FR-03](../../README.md#fr-03), [FR-04](../../README.md#fr-04), [UC-01](../../README.md#uc-01), [UC-02](../../README.md#uc-02), [UC-03](../../README.md#uc-03), [UC-04](../../README.md#uc-04), [UC-08](../../README.md#uc-08), [F1](../../README.md#f1), [F2](../../README.md#f2), [F3](../../README.md#f3), [F4](../../README.md#f4), [R1](../../README.md#r1), [R8](../../README.md#r8), [R12](../../README.md#r12), [R15](../../README.md#r15); [QA1](../../README.md#qa1), [QA4](../../README.md#qa4), [QA12](../../README.md#qa12), [QA46](../../README.md#qa46)

**Approval.** Employee 1 submitted Annual `#4`, 8–10 Mar 2027 (3 working days), saw Pending and signed out. The manager opened the latest details, dismissed the dialog and then [confirmed approval](manager-approval.png). A notification confirmed success and the refreshed queue no longer contained `#4`. The owner signed back in and saw [Approved](approved-outcome.png). PostgreSQL recorded manager 3, 11:11:46 UTC, a null reason and version 2.

*Related records:* [FR-04](../../README.md#fr-04), [FR-05](../../README.md#fr-05), [UC-09](../../README.md#uc-09), [R14](../../README.md#r14), [R20](../../README.md#r20), [D23](../../README.md#d23), [D39](../../README.md#d39); [QA2](../../README.md#qa2), [QA14](../../README.md#qa14)

**Rejection.** Employee 2 submitted Sick `#5`, 18–19 Mar (2 working days), saw Pending and signed out. Empty and whitespace-only reasons moved focus to the invalid field without sending a POST. The manager [confirmed rejection](manager-rejection.png). The success notification, refreshed queue without `#5` and [owner result after fresh login](rejected-outcome.png) matched PostgreSQL: manager 3, 11:11:58 UTC, version 2, “Team coverage is needed on these dates.” trimmed. Both decision times equalled updated times and displayed as 15:11 Mauritius.

*Related records:* [FR-04](../../README.md#fr-04), [FR-05](../../README.md#fr-05), [UC-10](../../README.md#uc-10), [R2](../../README.md#r2), [R14](../../README.md#r14); [QA3](../../README.md#qa3), [QA13](../../README.md#qa13), [QA14](../../README.md#qa14)

**Competing decisions.** While approval was open, an isolated SQL update changed the dates and duration of `#2` and advanced its version from 1 to 2. The browser still submitted version 1. The API returned 409 and left the request Pending. The UI warned the manager, refreshed the dates and did not resubmit. After a fresh review, Manager 4 rejected the request before Manager 3 confirmed. The second 409 preserved the winning decision at version 3. Opening the request from an outdated list returned 404 and offered no actions.

In a separate run, the agent released both browser POSTs for `#7` together. Rejection returned 200 and approval returned 409. Both queues emptied. The database recorded only Manager 4, the reason and one version increment. This did not test editing in the UI or balances.

*Related records:* [K5](../../README.md#k5), [NFR-05](../../README.md#nfr-05), [F3](../../README.md#f3), [F7](../../README.md#f7), [R18](../../README.md#r18), [R19](../../README.md#r19), [D21](../../README.md#d21), [D22](../../README.md#d22); [QA8](../../README.md#qa8), [QA24](../../README.md#qa24), [QA29](../../README.md#qa29)

**Interrupted decisions and session loss.** The agent inspected direct requests, the HttpOnly cookie, the CSRF header and the exact decision fields. Refresh recovered interrupted list and detail reads. An intercepted 400 retained the rejection reason; a 403 explained the access denial. When both rejection and queue refresh failed, actions remained blocked until a read succeeded. Reopening the same version restored the draft.

The UI treated a simulated 500 as an uncertain outcome, not a conflict. When the agent discarded a real 200 response for `#6`, the UI neither claimed success nor retried. The queue was empty and the database showed one approval. Removing the cookie caused real 401 responses on GET and decision requests with an explanation asking the user to sign in. The API suite covered exact expiry.

*Related records:* [K3](../../README.md#k3), [K5](../../README.md#k5), [NFR-04](../../README.md#nfr-04), [NFR-06](../../README.md#nfr-06), [NFR-12](../../README.md#nfr-12), [D14](../../README.md#d14), [D29](../../README.md#d29), [D31](../../README.md#d31), [D46](../../README.md#d46), [D47](../../README.md#d47), [D48](../../README.md#d48), [D49](../../README.md#d49); [QA30](../../README.md#qa30), [QA34](../../README.md#qa34), [QA35](../../README.md#qa35), [QA45](../../README.md#qa45), [QA47](../../README.md#qa47)

**Keyboard and layout checks.** Loading, empty, keyboard retry for both roles, Tab/Shift+Tab containment, visible focus, named alert dialogs, initial Cancel or reason focus, Escape/Cancel without writes, trigger focus restoration and invalid field association checked. Delayed confirmations disabled actions; repeated Enter sent one POST per decision. No horizontal overflow at sampled 360/768/1280 widths. See [B8](../../README.md#b8); not full WCAG or cancellation coverage.

*Related records:* [NFR-06](../../README.md#nfr-06), [D13](../../README.md#d13), [D28](../../README.md#d28), [D30](../../README.md#d30), [D31](../../README.md#d31); [QA30](../../README.md#qa30), [QA44](../../README.md#qa44), [QA47](../../README.md#qa47)

**Persistence and diagnostics.** After Compose restart without volume deletion, four public user records and six full request rows matched the pre-restart snapshot. Fresh owner sessions still showed `#4` and `#5`. No unexpected application console errors, credential/token or test reason matches in monitored console and checked Compose logs; empty local/session storage at login. Next.js DevTools reported no config, session or compilation issues with rejection open in development.

*Related records:* [QA9](../../README.md#qa9), [QA33](../../README.md#qa33), [QA41](../../README.md#qa41), [QA45](../../README.md#qa45)

**Regression.** ESLint with zero warnings, strict type check, host and Compose production builds passed. There was no frontend test script at this stage. Locked test restore and Release backend regression: **140 passed, 0 failed, 0 skipped**. Candidate manual checks, final regression and clean-checkout review remain separate.

[Regression commands](../../README.md#tests)

## Issue [#15](https://github.com/aspyring/leave/issues/15) cancellation verification

2026-12-18 · [#15](https://github.com/aspyring/leave/issues/15) depends on [#9](https://github.com/aspyring/leave/issues/9) and [#13](https://github.com/aspyring/leave/issues/13). Verified against main [`ba89f97`](https://github.com/aspyring/leave/commit/ba89f97) plus this branch. Disposable PostgreSQL test databases and a separate Compose project `leave-issue15-qa` (localhost 13215/18215, private DB volume, dummy users). No development DB reset.

**Cancellation permissions.** [Seven API cases](../../backend.tests/EmployeeCancellationTests.cs) covered cancellation by the owner and retrieval in a new session. Missing requests and requests belonging to another employee returned 404. Anonymous calls returned 401, role and CSRF failures returned 403, invalid fields returned 400 and stale or final requests returned 409. In direct HTTP checks as Employee 2, `#1` belonged to another employee and returned 404. For `#6` a stale version returned 409, the matching version returned 200 and a repeat returned 409. Responses specified `no-store`.

*Related records:* [FR-06](../../README.md#fr-06), [UC-05](../../README.md#uc-05), [F5](../../README.md#f5), [NFR-04](../../README.md#nfr-04), [D42](../../README.md#d42), [D47](../../README.md#d47), [D48](../../README.md#d48), [R13](../../README.md#r13), [R15](../../README.md#r15), [QA5](../../README.md#qa5), [QA15](../../README.md#qa15), [QA35](../../README.md#qa35)

**Concurrent updates and failures.** [Ten coordinated and failure cases](../../backend.tests/CancellationConcurrencyTests.cs) used independent clients. PostgreSQL process IDs confirmed that the clients waited behind the blocking transaction. Two cancellations, or cancellation competing with approval or rejection, produced one 200 and one 409. The tests covered both orders for the manager action. An overlapping submission checked first returned 409. When cancellation completed first, the replacement returned 201. A timeout, a suppressed write and an injected failure each returned 500, left the row unchanged and allowed a later cancellation.

*Related records:* [NFR-05](../../README.md#nfr-05), [D21](../../README.md#d21), [D22](../../README.md#d22), [D23](../../README.md#d23), [D33](../../README.md#d33), [R5](../../README.md#r5), [R18](../../README.md#r18), [R19](../../README.md#r19), [QA17](../../README.md#qa17), [QA39](../../README.md#qa39), [QA45](../../README.md#qa45)

**Confirmation and reuse of dates.** Using Playwright in Chromium, the agent submitted `#7` and saw Pending. The named confirmation dialog focused **Keep request**. Tab cycled within the dialog. Escape and **Keep request** both dismissed it without sending a POST. A delayed confirmation showed progress and disabled the controls. Repeated Enter presses sent only one POST. The agent checked the notification and Cancelled details, reloaded the page and checked that the manager queue was empty. Employee 1 then submitted replacement `#8` for 9 March 2027. The dialog fitted a 360 px screen.

*Related records:* [FR-03](../../README.md#fr-03), [FR-04](../../README.md#fr-04), [FR-06](../../README.md#fr-06), [NFR-06](../../README.md#nfr-06), [D28](../../README.md#d28), [D31](../../README.md#d31), [QA15](../../README.md#qa15), [QA30](../../README.md#qa30), [QA47](../../README.md#qa47)

**Stale actions.** A manager reviewing `#2` saw a conflict when trying to approve it after cancellation. The API also blocked rejection. When the manager acted first on `#3` and `#4`, the employee’s refreshed details showed Approved and Rejected respectively, explained the outcome and removed the cancellation control. A simulated outdated Pending view sent version 2 for `#9` when version 1 was stored. The API returned a real 409 without a retry. After a simulated 500 the refreshed view showed Pending. Removing the cookie before confirmation returned the user to login with an explanation.

*Related records:* [K5](../../README.md#k5), [QA8](../../README.md#qa8), [QA15](../../README.md#qa15), [QA47](../../README.md#qa47)

**Recovery after interruption.** When both the POST and recovery GET were interrupted, the error remained visible and actions were unavailable until a successful refresh. Dropping a committed response reloaded Cancelled without a false success toast ([B9](../../README.md#b9)). No unexpected console or page errors; guest/expired 401s, intended 409/500 and aborted requests were visible.

*Related records:* [K4.1](../../README.md#k4-1), [QA45](../../README.md#qa45), [QA47](../../README.md#qa47)

**Persistence.** Direct psql comparison across normal DB, API and frontend container restarts matched the selected fields on all eight rows then present (IDs, owners, start dates, statuses, versions, timestamps and decision fields). Six Cancelled rows had version 2, later UTC update times and null decision fields. A new GET by the owner for `#6` matched the original 200 response.

*Related records:* [D23](../../README.md#d23), [D39](../../README.md#d39)

**Regression.** Release suite **140 baseline → 157 passed, 0 failed, 0 skipped**. ESLint (zero warnings), strict type check and host/Compose production builds passed. Browser checks were automated, not candidate manual sign-off or a full accessibility audit. [FR-08](../../README.md#fr-08), [R7](../../README.md#r7), [QA19](../../README.md#qa19), [QA20](../../README.md#qa20), [QA38](../../README.md#qa38) and balance restoration are not verified.

[Regression commands](../../README.md#tests)

---

## Issue [#16](https://github.com/aspyring/leave/issues/16) decision metadata verification

2026-12-18 - [#16](https://github.com/aspyring/leave/issues/16) depends on [#10](https://github.com/aspyring/leave/issues/10) and [#13](https://github.com/aspyring/leave/issues/13). Earlier [#10](https://github.com/aspyring/leave/issues/10) and [#14](https://github.com/aspyring/leave/issues/14) evidence covered storage and employee retrieval. The manager saw only a status notification. At [`df18436`](https://github.com/aspyring/leave/commit/df18436) the manager also sees the validated POST response using the employee detail component. This is a confirmation, not [FR-10](../../README.md#fr-10) history. A lost response cannot be reconstructed from the pending queue.

**Fresh evidence on isolated dummy data.**

**Decision details for both roles.** Playwright: Employee 1 submitted two Annual requests. Manager approved `#1` and rejected `#2`. Each left the queue; each confirmation and the owner's detail after signing back in showed manager ID 3 and 18 Dec 2026, 17:38 Mauritius. Only `#2` showed the trimmed reason. The employee list showed both statuses.

*Related records:* [QA2](../../README.md#qa2), [QA3](../../README.md#qa3), [QA14](../../README.md#qa14), [FR-04](../../README.md#fr-04), [FR-05](../../README.md#fr-05), [R2](../../README.md#r2), [R14](../../README.md#r14), [D23](../../README.md#d23), [D39](../../README.md#d39)

**Persistence.** Compose project `leave-issue16-qa` (13216/18216): psql snapshots matched across down/up without volume removal (three IDs/roles, both request IDs, owners, statuses, versions and decision fields). Manager 3, version 2, decision = update at 13:38:01.867456 and 13:38:07.058192 UTC respectively; approval reason NULL. Owner GETs returned matching Z timestamps; Employee 2 received 404 for both IDs. [QA40](../../README.md#qa40) was partial at this stage: no single midnight journey used a fixed clock across both systems. The [later regression](MVP.md#diagnostics-and-time-boundaries) used separate clocks.

*Related records:* [QA9](../../README.md#qa9), [QA14](../../README.md#qa14), [K6.1](../../README.md#k6-1)

**Regression.** Release suite on main [`765134d`](https://github.com/aspyring/leave/commit/765134d) and after UI change: **157 passed, 0 failed, 0 skipped** each. Existing PostgreSQL tests cover blank reasons, forbidden/server-controlled fields, failed writes, terminal retries, stale versions, competing managers and cancellation races ([QA8](../../README.md#qa8), [QA13](../../README.md#qa13), [QA15](../../README.md#qa15), [QA24](../../README.md#qa24), [QA29](../../README.md#qa29)). Pending and Cancelled have no decision fields. No duplicate tests added. Backend log search found no dummy reason. Frontend strict lint, production build, type check and Compose build passed.

*Related records:* [QA33](../../README.md#qa33), [K3](../../README.md#k3), [K4](../../README.md#k4), [K5](../../README.md#k5)

**Risk review.** [K3](../../README.md#k3) ([NFR-04](../../README.md#nfr-04)): the cookie policy, CSRF and ownership checks did not change. The UI shows the manager ID, not account details.

[K4](../../README.md#k4) and [K5](../../README.md#k5) ([NFR-05](../../README.md#nfr-05), [D21](../../README.md#d21), [D22](../../README.md#d22), [D39](../../README.md#d39), [R13](../../README.md#r13), [R14](../../README.md#r14), [R19](../../README.md#r19)): after locking the employee row, the service checks the Pending state and reviewed version again. It saves the status, actor, UTC time, reason and version together. A competing decision cannot replace the first committed outcome.

[K6.1](../../README.md#k6-1): both roles use the same Mauritius time formatter. [K10](../../README.md#k10) and [K11](../../README.md#k11): the saved confirmation is not decision history. Candidate review remained open. This check revealed no new persistence defect and did not change the design.

## Issue [#18](https://github.com/aspyring/leave/issues/18) working-day consistency

2026-12-18 - [#18](https://github.com/aspyring/leave/issues/18) depends on closed [#9](https://github.com/aspyring/leave/issues/9). For [UC-03](../../README.md#uc-03), [FR-02](../../README.md#fr-02), [FR-07](../../README.md#fr-07), [NFR-07](../../README.md#nfr-07) and [R5](../../README.md#r5), [R6](../../README.md#r6), [R16](../../README.md#r16), [R17](../../README.md#r17), [R20](../../README.md#r20), the form counts weekdays including both endpoints whenever dates change and validates again on submit. Only type and dates are sent. [D19](../../README.md#d19), [D20](../../README.md#d20) reject zero weekdays and cross-year requests. [D23](../../README.md#d23): the form compares dates with today in Mauritius and advances ISO dates in UTC rather than device time. [D43](../../README.md#d43): the API calculator remains authoritative. Confirmation and saved views use the returned `daysTaken` rather than recalculating historical records.

**Local results at [c450bff](https://github.com/aspyring/leave/commit/c450bff).**

**Backend tests.** Base [7b01470](https://github.com/aspyring/leave/commit/7b01470): 157 backend tests passed. Final: 159 passed, none failed or skipped (15 calculator tests including new Friday-Sunday and leap cases). Run `dotnet test backend.tests --no-restore -c Release`; append `--filter FullyQualifiedName~LeaveCalculatorTests` for the subset.

**Frontend tests.** From frontend: `node --test working-days.test.mjs` 17/17, including missing/impossible, past, reversed, year boundary, upper sentinel and Mauritius midnight. `npm run lint -- --max-warnings 0`, `npm run typecheck` and `npm run build` succeeded.

**Duration across all views.** The isolated Compose project `leave-issue18-qa` used ports 13218/18218 and a fresh PostgreSQL database. In Playwright, Employee 1 chose Annual leave from Friday 4 to Monday 7 June 2027. Neither weekday was a holiday. The preview showed 2 days. Pressing Enter sent only `leaveTypeCode`, `startDate` and `endDate`. The API returned 201 for `#1` with `daysTaken` of 2. The confirmation, My requests, detail and manager queue all showed 2 days. The database showed Pending with `days_taken` of 2.0. Employee 2 submitted Sick leave directly for 11–14 June. For `#2` the API and queue showed 2 and SQL showed 2.0.

*Related records:* [QA18](../../README.md#qa18), [K6.1](../../README.md#k6-1)

**Validation and layout.** For February 2027, the live preview showed 1 day for 1 February, 5 for 1–5 February, 1 for 5–7 February and 1 for 6–8 February. Reversing the dates, crossing years or clearing the end date replaced the estimate. Pressing Enter for 6–7 February displayed weekday guidance and focused End date. A direct POST for 12–13 June returned 400. The only request at that point (`#1`) and its full-row checksum were unchanged. The preview showed 3 days for 28 February to 1 March 2028 in a 320 px frame (client and scroll widths both 305 px).

*Related records:* [K9](../../README.md#k9)

[K6.1](../../README.md#k6-1): matching cases mitigate drift; device clock and time zone data can still differ from the server. [K9](../../README.md#k9) checks are samples, not an accessibility audit. [K10](../../README.md#k10), [K11](../../README.md#k11): evidence scoped to these builds; candidate review pending. The initial browser session check failed during API startup. Retry reached login. The checks found no calculation discrepancy or product defect. [K6](../../README.md#k6) unchanged: no holiday deduction, coverage-year gate or half days; no holiday or half-day QA sign-off. Neither balances nor [D1](../../README.md#d1)–[D49](../../README.md#d49) changed.
