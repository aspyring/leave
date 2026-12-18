<!--
Delete every guidance comment like this one before submitting, and search the file for "TODO" to make sure nothing is left unfilled.
-->

# Leave Management

A leave-management app where an employee requests time off, a manager approves or rejects it, and the employee can return later to see the saved outcome. Planned for the take-home assessment for Grubbs Co. (Product Full Stack Engineer).

| | |
|---|---|
| Repository | [aspyring/leave](https://github.com/aspyring/leave) |
| Task board (GitHub Project) | [Leave Management System](https://github.com/users/aspyring/projects/2) (access may be restricted) |
| Initial plan snapshot | [Planning board](./docs/evidence/github-projects-board.jpg) — capture date unconfirmed |
| Pull request | [#28](https://github.com/aspyring/leave/pull/28) — see [evidence](#pull-request) |
| Submitted | Not submitted |
| Planning status | D1–D49 confirmed. Local infrastructure, authentication and both employee → manager → employee browser journeys verified by automation. [Candidate review and final QA remain open](#submission-readiness). |

## Contents

1. [Product summary](#1-product-summary)
2. [Setup guide](#2-setup-guide)
   - [Try both browser workflows](#try-both-browser-workflows)
   - [Employee requests API](#employee-requests-api)
   - [Manager requests API](#manager-requests-api)
3. [Plan](#3-plan)
   - [Verification plan](#37-verification-plan)
   - [Definition of Done](#definition-of-done)
   - [Requirements](#39-requirements)
     - [Functional requirements](#functional-requirements)
     - [Non-functional requirements](#non-functional-requirements)
4. [Decision log](#4-decision-log)
5. [Framework and technology choices](#5-framework-and-technology-choices)
6. [The journey](#6-the-journey)
7. [Rules and assumptions](#7-rules-and-assumptions)
8. [Task tracking and evidence](#8-task-tracking-and-evidence)
9. [QA record](#9-qa-record)
10. [Defects, fixes and retests](#10-defects-fixes-and-retests)
11. [Status and limitations](#11-status-and-limitations)
12. [Effort and AI record](#12-effort-and-ai-record)
13. [System design](#13-system-design)
    - [Use case diagram](#131-use-case-diagram)
    - [Use case traceability](#use-case-traceability)
    - [Entity relationship diagram](#132-entity-relationship-diagram)
    - [Class diagram](#133-class-diagram)
    - [Data flow diagram](#134-data-flow-diagram)
    - [Design deliverables](#135-design-deliverables)

---

## 1. Product summary

<!-- Two or three sentences: who it is for, the core outcome, and what you chose to leave out. -->

The application is intended for employees who need to request time off and managers who need to review those requests. It provides a shared, persistent record of requests and decisions, replacing informal messages. The planned scope excludes reporting hierarchies, payroll integration and statutory eligibility or accrual calculations.

---

## 2. Setup guide

This setup starts the frontend, API and PostgreSQL ([#6](https://github.com/aspyring/leave/issues/6)), initializes the core leave database ([#7](https://github.com/aspyring/leave/issues/7)), and serves the [authentication](#authentication-api), [employee](#employee-requests-api) and [manager](#manager-requests-api) APIs. [Frontend authentication](https://github.com/aspyring/leave/issues/12) is available. Employees can submit and inspect requests in the browser. Managers can [review and decide requests in the browser](#try-both-browser-workflows).

### Prerequisites

Use Docker with Linux containers and Docker Compose v2 or v5. Verified on Windows with Docker Desktop **4.102.0**, Docker Engine **29.10.1** and Compose **v5.8.1**. Host Node.js and .NET are only needed for checks outside Docker.

### Clone and configure

```powershell
git clone https://github.com/aspyring/leave.git
cd leave
Copy-Item .env.example .env
```

Set a local-only `POSTGRES_PASSWORD` in the ignored `.env` before first startup. On macOS or Linux, use `cp .env.example .env` to copy it.

Generate `JWT_SIGNING_KEY` in that same ignored file. In PowerShell:

```powershell
$keyBytes = New-Object byte[] 32
$keyGenerator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $keyGenerator.GetBytes($keyBytes) } finally { $keyGenerator.Dispose() }
[Convert]::ToBase64String($keyBytes)
```

On macOS/Linux use `openssl rand -base64 32`. Copy the output into the ignored file; don't share it. For a host-run API set `Authentication__SigningKey` instead.

| Variable | Purpose |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER` | Name and user for the local PostgreSQL database (both default to `leave`). |
| `POSTGRES_PASSWORD` | Required local database password, supplied to PostgreSQL and the API, never the frontend. |
| `JWT_SIGNING_KEY` | Required backend-only Base64 signing key (generate 32 random bytes as above); the API fails startup on a missing or invalid key. Changing the key invalidates existing sessions. |
| `DEMO_ACCOUNT_PASSWORD` | Optional local-only password for **new** demo accounts. Omit for the public demo default below, or set to an empty value to skip creating demo accounts. Neither option changes an existing account. |
| `FRONTEND_ORIGIN` | Exact browser origin the API allows through credentialed CORS. Defaults to `http://localhost:3000`; omit the trailing slash. |
| `NEXT_PUBLIC_API_BASE_URL` | Browser-facing API origin. Defaults to `http://localhost:8080`. Next.js embeds it at build time; rebuild the frontend after changing it. |

Use `localhost` and the same scheme for both browser URLs; do not mix `localhost` and `127.0.0.1`. These HTTP defaults are for local use only. PostgreSQL initializes its database/user/password on an empty volume; editing those variables later does not update an existing database.

### Build and start

```powershell
docker compose config --quiet
docker compose up -d --build --wait --wait-timeout 120
docker compose ps
```

| Service | Address / check |
|---|---|
| Frontend | [http://localhost:3000](http://localhost:3000) opens sign-in or restores your session. Use a [seeded account](#seeded-test-users); expect Employee home or Manager home. |
| ASP.NET Core API | [http://localhost:8080/api/health](http://localhost:8080/api/health) for API liveness, or [http://localhost:8080/api/health/database](http://localhost:8080/api/health/database) for the database round trip. Both return `{"status":"ok"}` when available; the database endpoint returns HTTP 503 when it cannot connect. |
| PostgreSQL | Compose service `db`, no published host port. Inspect with `docker compose exec db psql -U leave -d leave` using the default database/user. |

The frontend and API bind to host loopback only. Next.js serves the page; the browser calls ASP.NET Core directly, which runs a read-only `SELECT 1` for the database health endpoint. There is no Next.js proxy.

The API applies EF Core migrations and seeds missing reference data and enabled demo accounts before accepting requests. If an endpoint is briefly unavailable just after Compose reports the containers running, check `docker compose logs backend` for **Database migrations and seed completed**. A migration or seed failure stops API startup rather than serving against an incomplete schema.

### Seeded test users

Compose defaults to the public password `LeaveDemo-Local-2026!` for these synthetic local accounts. The database stores only ASP.NET Core Identity password hashes.

| Role | Email |
|---|---|
| Employee 1 | `employee1@example.test` |
| Employee 2 | `employee2@example.test` |
| Manager | `manager@example.test` |

The seed also adds the `Annual` and `Sick` leave types. It does not create requests. Run `docker compose restart backend` to rerun the seed without resetting data. Existing users and leave types are matched by email and type code; no rows are overwritten. To apply a changed environment value, recreate the backend with `docker compose up -d backend`; a new password only applies to accounts created after the change.

Open `/login` in a fresh browser profile. Sign in, refresh and check the name, email and role. Try the other role’s URL (`/employee` or `/manager`); expect your own home instead. **Sign out** before switching accounts. A guest opening either URL should return to sign-in. The former health button is replaced by sign-in; use the API health links above for diagnostics.

### Try the employee interface

1. Sign in as Employee 1. In **My requests**, select **New request**, choose Annual or Sick and enter an inclusive date range with at least one weekday, starting today or later in Mauritius, within one calendar year.
2. Select **Submit request**. Look for the success notification and the refreshed Pending row. Open the row for its saved duration and submission time. If saving is uncertain, check **My requests** and refresh before considering another submission. To test cancellation, open a separate Pending row, select **Cancel request**, then **Keep request** or Escape. Reopen and **Confirm cancellation**. Refresh to see Cancelled, check the manager queue, then submit the same dates again as the owner.
3. Sign out and follow the [manager steps](#try-both-browser-workflows). **Refresh** rereads the current view; decisions are not pushed live.

### Try both browser workflows

1. **Approval:** Submit as Employee 1 using the steps above. Note the dates and request number, confirm Pending, then sign out. Sign in as Manager. In **Pending requests**, open the matching employee and request, check the dates and saved working days, and select **Approve**. Press Escape to verify dismissal, then reopen and select **Confirm approval**.
2. Check the saved Approved outcome, manager ID and Mauritius decision time and that the row leaves the queue. Sign out, sign back in as Employee 1 and open the request. Expect **Approved**, the manager ID and decision time in Mauritius, with no rejection reason.
3. **Rejection:** Sign out and submit different dates as Employee 2. Check Pending, sign out, then sign in as Manager and open that request. Select **Reject**, try **Confirm rejection** with only spaces and check the inline error. Enter a reason suitable for the employee, then confirm. Verify the saved Rejected outcome, reason, manager ID, Mauritius time and queue removal. Sign out and sign back in as Employee 2. Open the row and check **Rejected**, the reason, manager ID and time.
4. **Optional stale review:** In two independent browser profiles, open the same new Pending request as Manager. Decide in one, then confirm in the other. Expect a conflict and a fresh queue, not a second decision. If a write cannot be confirmed, check the refreshed queue and reopen the request if still Pending. Absence is not proof of which decision won.

Keep both origins on `localhost`, not a mix of `localhost` and `127.0.0.1`. If session verification fails, check the API health, allowed origin and browser cookie settings, then **Retry**. If sign-out is unconfirmed, do not assume the session is closed; retry or reload to check it.

### Authentication API

| Endpoint | Access and result |
|---|---|
| `POST /api/auth/login` | Public with CSRF checks; accepts JSON `email` and `password`. Returns a safe identity and sets the cookie on success; invalid credentials return generic 401. |
| `GET /api/auth/me` | Returns `id`, `displayName`, `email` and `role` using the validated subject and a database projection; missing/invalid session or missing/changed account role returns 401. |
| `POST /api/auth/logout` | Authenticated and CSRF-protected. Deletes the matching cookie and returns 204. An expired session returns 401; the frontend clears its local state on 401, and does not treat a 403 or network failure as confirmed logout. |

The API is protected by default; login and both health checks are public. Separate Employee and Manager policies have no role inheritance. Authorization uses the signed claims, not a client-supplied role or user ID. Login uses the existing PasswordHasher-compatible hashes (email is normalized, password whitespace is preserved); supported older hashes upgrade on successful verification. Errors use ProblemDetails with a trace ID; logs record outcomes, not credentials or request bodies.

The API issues a **60-minute HS256 JWT** only in the host-only `leave_auth` cookie (HttpOnly, SameSite=Lax, Path=/api). The validation clock rejects the JWT at `exp` with no grace period. API responses use `Cache-Control: no-store`; there is no bearer-header fallback. Browser requests go directly to the API with `credentials: "include"`. Unsafe methods require the configured exact `Origin` and `X-CSRF-Protection: 1` before authentication/authorization. Missing/invalid CSRF inputs yield 403, then otherwise missing authentication yields 401 and insufficient role yields 403. Trusted preflight is unauthenticated. Add future methods explicitly to the CORS allowlist as their endpoints ship; do not weaken the unsafe-method check.

Compose and the host-run HTTP profile explicitly select `LocalAssessment` and opt into non-Secure cookies over loopback HTTP. Outside this exception, configure an HTTPS frontend origin and serve the API over HTTPS with a trusted certificate; HTTP API traffic is refused and cookies are Secure. Keep the frontend and API on the same hostname and scheme. Production does not create demo accounts; never reuse a demo database for production. See [K3](#k3) for the assessment trade-offs.

**Direct API check (PowerShell at default ports):** Use a disposable in-memory cookie jar. Substitute the configured frontend origin and the local demo password if overridden.

```powershell
$api = 'http://localhost:8080'
$headers = @{ Origin = 'http://localhost:3000'; 'X-CSRF-Protection' = '1' }
$credentials = @{ email = 'employee1@example.test'; password = 'LeaveDemo-Local-2026!' } | ConvertTo-Json
Invoke-RestMethod "$api/api/auth/login" -Method Post -ContentType 'application/json' -Headers $headers -Body $credentials -SessionVariable leaveSession
Invoke-RestMethod "$api/api/auth/me" -WebSession $leaveSession
Invoke-WebRequest "$api/api/auth/logout" -Method Post -Headers $headers -WebSession $leaveSession -UseBasicParsing | Select-Object StatusCode
```

Repeat with the manager and confirm `/api/auth/me` returns 401 after logout. Omit either CSRF header on an unsafe request and expect 403. Do not print cookie values or dump the jar as QA evidence.

### Employee requests API

[Issue #9](https://github.com/aspyring/leave/issues/9) uses the existing Employee policy and API-owned cookie. The employee ID comes from the validated JWT subject, never from request data.

| Endpoint | Success |
|---|---|
| `POST /api/employee/requests` | 201 with the saved request and a detail `Location` header |
| `GET /api/employee/requests` | 200 with only the signed-in employee's requests, newest first (ID breaks timestamp ties); `[]` if empty |
| `POST /api/employee/requests/{id}/cancel` | `{"reviewedVersion":1}` → 200 with the committed Cancelled request; use the version shown in the opened detail |
| `GET /api/employee/requests/{id}` | 200 for an owned request; the same 404 for a missing or foreign-owned ID |

Creation accepts only `leaveTypeCode` (`Annual` or `Sick`), `startDate` and `endDate` (ISO `yyyy-MM-dd`). The API rejects unknown JSON properties, invalid dates, a start before today in Mauritius, cross-year ranges, date sentinels that Npgsql represents as infinity, and ranges with no weekdays (400). It stores the inclusive Monday–Friday count, `Pending`, `FullDay`, version 1 and UTC timestamps. Responses contain the request ID, type code, dates, day part, persisted duration/status, timestamps, version and any saved decision fields (`decidedById`, `decidedAt`, `rejectionReason`); they omit the employee ID and credentials.

**Cancellation ([#15](https://github.com/aspyring/leave/issues/15)).** Send only a positive integer `reviewedVersion`. Missing, malformed or extra fields return 400. The same cookie, CSRF, role and no-store rules apply. Missing and foreign IDs both return 404. A terminal state or changed version returns 409. R19 and D22 explicitly require a reviewed version for manager decisions; this endpoint uses the same precondition so confirmation cannot silently target changed Pending details. Never retry with a newer version automatically.

The service locks the JWT employee row (including the current role check), then queries by owner and ID in a separate Read Committed statement. The first tracked read happens after the wait. Cancellation retains the row and creation time, increments the EF concurrency token once, updates UTC `updatedAt` and leaves manager, decision time and reason null. One scoped context saves and commits before success. Early returns dispose the transaction. A failed or suppressed update without a real state change is not a 409. No balance changes: [#17](https://github.com/aspyring/leave/issues/17) must restore reserved days inside this same lock and transaction before saving.

Overlap is checked across leave types against the employee's Pending or Approved calendar ranges, including a shared weekend date (409). Rejected and Cancelled rows do not block submission. The API locks that employee's user row with parameterized `FOR UPDATE` inside a Read Committed transaction. The separate post-lock query sees the previous writer's commit. Account role, date and overlap checks run inside the transaction, and 201 is returned only after commit. No schema changes or automatic transaction retries were added.

The API retains `Cache-Control: no-store` and ProblemDetails. Unsafe requests require the configured Origin and `X-CSRF-Protection: 1` before role checks (invalid CSRF: 403; valid CSRF but missing session: 401; manager: 403). Database failures are not overlap conflicts. Use a distinct cookie jar per signed-in role.

**Manual API and database check:** Use a separate Compose project and volume for verification. Copy the example environment configuration with fresh local secrets and override frontend/backend port lists to unused loopback ports; set `FRONTEND_ORIGIN`, `NEXT_PUBLIC_API_BASE_URL` and the client URLs to match. Do not publish PostgreSQL. After the sign-in commands above for Employee 1, submit a future Friday–Monday in the same year (replace example dates if in the past):

```powershell
$requests = "$api/api/employee/requests"
$body = @{ leaveTypeCode = 'Annual'; startDate = '2027-02-05'; endDate = '2027-02-08' } | ConvertTo-Json
$created = Invoke-RestMethod $requests -Method Post -ContentType 'application/json' -Headers $headers -Body $body -WebSession $leaveSession
Invoke-RestMethod "$requests/$($created.id)" -WebSession $leaveSession
Invoke-RestMethod $requests -WebSession $leaveSession
```

Confirm two days, Pending and version 1. Repeat list/detail as Employee 2; confirm no foreign rows and 404 on the copied ID. Try manager POST, missing/incorrect dates, an active overlap and missing CSRF. Inspect the rows with `docker compose exec db psql` using the same isolated project/config and its configured database user/name. Compare owner, dates, duration, status and version before and after `docker compose down` / `up -d` without deleting volumes. Sign in again and compare the saved detail. Do not save cookies, JWTs or login inputs as evidence.

### Manager requests API

[Issue #10](https://github.com/aspyring/leave/issues/10) implements the shared queue for **any** manager (D3, R1, UC-08–10). Use a separate manager cookie jar. As for submissions, POST requires the exact configured `Origin` and `X-CSRF-Protection: 1` before authentication. Invalid CSRF → 403; missing/expired session → 401; Employee → 403. Responses are no-store.

| Endpoint | Input and result |
|---|---|
| `GET /api/manager/requests/pending` | 200, all Pending requests, oldest creation first then lowest ID; `[]` if empty |
| `GET /api/manager/requests/{id}` | 200 for a Pending request; 404 if absent or terminal. This is not a history endpoint. |
| `POST /api/manager/requests/{id}/approve` | `{"reviewedVersion":1}` → 200 with committed Approved outcome |
| `POST /api/manager/requests/{id}/reject` | `{"reviewedVersion":1,"reason":"Coverage unavailable"}` → 200 with committed Rejected outcome |

Reads include request ID, employee ID and display name, type code, dates, day part, duration, status, creation/update times and version. Submit the **version actually reviewed**, not a hard-coded 1. Missing, non-integer or non-positive versions, unknown properties, and missing, blank or NUL-containing rejection reasons return 400. The API trims the reason. Approval accepts no reason. A missing request returns 404 on decision; a stale version or terminal state returns 409. Reload the queue and review the current details before any new decision. Do not automatically retry after a conflict or uncertain failure.

The service projects only the owner ID, locks that Employee row with the [same protocol as submission](#employee-requests-api), rechecks the signed subject's Manager role and first loads the tracked request **after** waiting. It checks owner, Pending and version, then saves once using the original version as the EF concurrency token. One scoped context and one Read Committed transaction cover the operation. Success follows commit; early exits dispose the transaction. A timeout or unrelated write failure is a safe 500, not a stale decision.

The result uses the employee request response shape. Every decision stores the manager ID from the validated subject, the same UTC instant for `decidedAt` and `updatedAt`, the reason only for rejection, and version + 1. The owner's existing list/detail reads return the saved outcome. [#16](https://github.com/aspyring/leave/issues/16) shows the saved response above the manager queue until the next review or page reload. See [both roles](#issue-16-decision-metadata-verification). R14, D39 and the existing database checks require persistence **with** the decision, not in a later write.

**Manual check:** Use the isolated setup above with distinct sessions. Submit as each employee, inspect both queue details as manager, then send the two different actions using the corresponding versions. Try a blank reason, a stale version, an employee decision and a repeat decision. Compare the saved fields in PostgreSQL with each owner's list/detail after fresh sign-in and again after a non-destructive restart. See [#10 evidence](#issue-10-manager-endpoint-verification).

### Stop and reset

```powershell
docker compose down       # stops containers, keeps data
docker compose down -v    # destructive: deletes the database volume
```

The PostgreSQL 18 named volume mounts at `/var/lib/postgresql`, which contains its version-specific data directory. Use ordinary `down` to preserve it.

### Tests

Host build checks, using the SDK in [global.json](./global.json) and Node.js 24.13.0:

```powershell
dotnet restore backend/Leave.Api.csproj --locked-mode
dotnet build backend/Leave.Api.csproj --no-restore
dotnet tool restore
dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/Leave.Api.csproj
cd frontend
npm ci
node --test working-days.test.mjs
npm run lint -- --max-warnings 0
npm run build
npm run typecheck
```

With Docker running in Linux-container mode, run the [D33](#d33) PostgreSQL-backed suite from the repository root. It starts its own disposable database; the Compose stack does not need to run.

```powershell
dotnet restore backend.tests/Leave.Api.Tests.csproj --locked-mode
dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release
```

See [#8](#issue-8-authentication-verification), [#9](#issue-9-employee-request-verification) and [#10 evidence](#issue-10-manager-endpoint-verification) for coverage and remaining manual QA.

### Infrastructure verification

Initial infrastructure verification was performed on 2026-12-18 from the working tree on `main` (base `eae992e`). See the separate clean-checkout results below for the later persistence implementation.

| Check | Observed result |
|---|---|
| Build and versions ([QA41](#qa41)) | Local backend build, frontend lint, production build and strict type check passed. Both container builds passed with lockfiles. .NET SDK 10.0.404 (C# 14 default), ASP.NET Core 10.0.15, Npgsql 10.0.4, Node.js 24.13.0, Next.js 16.5.3, React 19.3.1, TypeScript 5.9.3, Tailwind CSS 4.3.5 and PostgreSQL 18.7. shadcn/ui was initialized with CLI 4.24.1. |
| Startup and exposure ([QA26](#qa26), infrastructure subset) | All services started. Frontend and API published only on `127.0.0.1`; PostgreSQL was healthy and had no published port. |
| Connectivity ([QA42](#qa42), infrastructure subset) | Browser health check reached the API directly. A request with the configured origin received credentialed CORS headers; a different localhost port did not. With PostgreSQL stopped, API liveness stayed at HTTP 200 and the database probe returned HTTP 503. After restart the probe returned HTTP 200. |
| Persistence ([QA9](#qa9), infrastructure subset) | Wrote a disposable PostgreSQL marker row, ran `docker compose down` and `docker compose up -d --wait --wait-timeout 120`, read the same marker, then removed the probe table. No leave data was tested. |

### Clean-checkout verification

**Mandatory regression, 2026-12-18:** separate clean local clone at verified upstream main `74b97ea`, Compose project `mvp7418`, fresh volume, default ports. The example alone failed configuration as expected (empty signing key). Set a disposable PostgreSQL password and generated 32 random bytes as above; config, both image builds and documented startup passed. Only 127.0.0.1:3000/8080 published. Both health URLs returned ok, all three demo logins and direct browser/API/database workflows worked. No extra application setup needed; allow API initialization time. This checks the tracked files, not a fresh remote download or cold image cache.

After `docker compose down` and `docker compose up -d --wait --wait-timeout 120`, one InitialLeaveSchema migration remained; ordered full-row checksums matched for 3 users, 2 types and 7 requests including decisions. [Owner after restart](./docs/evidence/mvp-restart.png). Later checks added two requests. Final down retained the isolated volume. No development database reset.

**Historical setup check:**

| Item | Result |
|---|---|
| Date and revision | 2026-12-18, local clone of `f2441cb` |
| Commands run | Copied the example environment, set a disposable database password, ran `docker compose config --quiet` and `docker compose up -d --build --wait --wait-timeout 120`. Used a separate project with loopback ports 23000/28080 to avoid the running development stack. |
| What worked | Both images built; frontend HTTP, API liveness, database health and matching CORS origin worked. PostgreSQL had no published port. The empty volume acquired one migration, two employees, one manager and two leave types. |
| What was not verified | A fresh clone using the default host ports, sign-in and end-to-end leave workflows. |

---

## 3. Plan

This section contains the consolidated pre-coding plan, with decisions D1–D36 confirmed on 2026-12-17. Commit and retain this baseline before feature coding; record subsequent changes in [3.8 Changes to the plan](#38-changes-to-the-plan). The [requirements](#39-requirements) formalise the planned scope. Implementation details, source verification and delivery evidence remain open; see [scope boundaries](#scope-boundaries-and-open-decisions).

### 3.1 Journey map

The planned journey uses role-specific dashboards and a shared layout ([D30](#d30)). Feedback follows [D31](#d31). Optional capabilities remain subject to [3.5 Priorities](#35-priorities).

| Step | Employee | Manager | What is saved |
|---|---|---|---|
| Sign in | Enter credentials; land on employee dashboard | Enter credentials; land on manager dashboard | Existing seeded identity; authenticated session established |
| Submit a request | Choose type and valid dates, review day count, submit; receive success feedback | — | Pending request and reservation if balances are delivered |
| Review pending requests | View own requests and their status; view balances if delivered | Open shared pending queue and request details | No state change |
| Edit or cancel | Edit own pending request if editing is delivered; confirm cancellation | Reload details if another user changes the request | Valid edit or cancellation; reservation adjusted/restored if applicable |
| Decide (approve / reject) | — | Review current details, confirm decision; enter non-blank reason for rejection | Status, deciding manager, timestamp and rejection reason; reservation retained/restored if applicable |
| See the outcome later | Sign in again; see saved status and rejection reason where applicable | View general decision history if delivered | Existing decision remains available |
| Recover from failure | Correct validation errors; retry only where safe; sign in again on expiry | Reload and review after conflict; confirm again before deciding | Failed operations do not partially update requests or balances |

Planned screens and feedback are described in [section 6](#6-the-journey); verify with [QA46](#qa46) and [QA47](#qa47).

### 3.2 Open questions and my answers

<!-- Starter questions: edit, replace and add your own. Answer each with a justified assumption. -->

| # | Open question | My answer / assumption | Why |
|---|---|---|---|
| Q1 | Can an employee cancel a pending request? | Yes, while it is still pending. A decided request cannot be cancelled. | Lets employees withdraw a request they no longer need while keeping decided outcomes final. |
| Q2 | Do weekends and public holidays count as days taken? | No. Weekends and Mauritian public holidays are both excluded from the day count. | Days taken should reflect the working days actually missed. |
| Q3 | Can requests overlap, and can past dates be requested? | No to both: overlapping requests and requests that start in the past are blocked. | Prevents double-counting days and backdated requests. |
| Q4 | Is a reason required when a manager rejects? | Yes, a reason is required. | Employees can return later and understand why a request was rejected. |
| Q5 | Is there a leave balance, and what happens at zero? | Yes, one balance per leave type and calendar year. Days are reserved when a request is submitted and restored if it is rejected or cancelled. A request that exceeds the remaining balance is blocked. | Keeps the balance accurate at every moment, so two pending requests cannot overspend together. |
| Q6 | Which manager decides: any manager, or the employee's own? | Any manager can decide any pending request. | One shared review queue, with no reporting lines to maintain. |
| Q7 | Are half days or leave types supported? | Two leave types: annual leave and sick leave, each with its own balance. Half days are supported; a half day counts as 0.5 of a working day. | The proposed amounts use a statutory reference pending primary-source verification (see A1); half days make balances fractional. |
| Q8 | Can managers request leave for themselves? | No, only employees request leave. | Avoids a manager deciding their own request and keeps the access model simple. |
| Q9 | What happens for dates outside the years with seeded holidays? | Requests are only accepted within 2026 or 2027 when holiday support is delivered; cross-year requests are rejected. | The day count is never silently wrong. |
| Q10 | How does an employee pick a half day? | Only as a single-day request, either morning or afternoon. A multi-day request always covers whole days. | Keeps the day count and overlap rules simple. |
| Q11 | Can an employee edit a pending request? | Yes, while it is still pending. | Fixing a mistake should not need a cancel and resubmit. |
| Q12 | What does a manager see beyond requests waiting for a decision? | A pending queue plus a history of decided (approved or rejected) requests. | Managers can check earlier outcomes without asking employees. |
| Q13 | Can a request contain no working days? | No. Reject it with clear feedback. | No working time would be missed. |
| Q14 | How are yearly balances handled? | Separate allocations per employee, leave type and calendar year, without accrual or carry-over. Reject cross-year requests. | Avoids splitting deductions between years. |

### 3.3 Assumptions

| ID | Assumption | Impact if wrong |
|---|---|---|
| A1 | The proposed annual allocation is 22 annual leave days and 15 sick leave days per year, provisionally based on the Mauritius Workers' Rights Act 2019 as amended for a full-time private-sector worker; the statutory basis remains unverified. Eligibility rules (qualifying period, accrual, part-time pro-rata, carry-over) are not modelled. | The seeded balances would need changing; the rules do not depend on the exact numbers. |
| A2 | Managers share one review queue: any manager can see and decide any pending request. | If managers were scoped to teams, the data model would need a manager-to-employee link and the API an extra check. |
| A3 | Mauritian public holidays are stored as a seeded list of dates for the years the exercise covers (2026 and 2027; official source and dates: TODO). | Incorrect or incomplete seed dates would produce inaccurate day counts; unsupported years are rejected when holiday support is delivered. |
| A4 | Three users are seeded: 2 employees and 1 manager, the minimum the brief requires. | The any-manager rule cannot be shown with a second manager; add a seeded user if needed. |

**Source for A1:** Workers' Rights Act 2019 (Act No. 20 of 2019) as amended. Annual leave is described as 22 working days (20 plus 2 additional) and sick leave as 15 working days. Figures checked on 2026-12-17 against secondary summaries only. TODO: confirm against the Act's text (the annual and sick leave sections and later amendments) before submitting. Not legal advice; the rules in this project are proposals for this exercise.

### 3.4 Proposed rules

These are proposals for this exercise, not company policy. R3 balance checks, R4 and R7 apply if FR-08 is delivered; R6 always excludes weekends and excludes public holidays if FR-09 is delivered; R9 applies with FR-09. Half-day clauses in R5 and R10 apply if FR-12 is delivered, edit rules in R11 apply if FR-11 is delivered, and the history portion of R12 applies if FR-10 is delivered. The core role, state, date and integrity rules remain mandatory. See [priorities](#35-priorities) and [requirements](#39-requirements).

| ID | Rule | Enforced in (UI / API / DB) | Rationale |
|---|---|---|---|
| <a id="r1"></a>R1 | Any manager can approve or reject any pending request; employees cannot decide. | API (role check) and UI | Matches Q6; employees must never reach the decision actions. |
| R2 | Rejecting a request requires a non-empty reason. | API validation and UI | Matches Q4. |
| R3 | Each request is for one leave type (annual or sick) and is checked against the remaining balance of that type and calendar year. | API and UI | Matches Q7 and the balance feature. |
| R4 | Seeded balances per employee per supported calendar year: 22 annual days and 15 sick days (subject to A1 verification). | Seed data | Matches A1. |
| R5 | A new request is blocked if it starts in the past or overlaps another pending or approved request of the same employee. Overlap is checked at half-day level, so a morning request and an afternoon request on the same date do not overlap. Rejected and cancelled requests do not count. Inclusive calendar date ranges are compared, even if their intersection contains only a non-working date; opposite single-day halves remain compatible when half days are delivered. | API and UI | Matches Q3 and Q7; [D41](#d41). |
| R6 | Days taken are the working days in the range, excluding weekends and Mauritian public holidays. | API and UI | Matches Q2; the API and UI must show the same number. |
| R7 | Days are reserved from the balance when a request is submitted, and restored if it is rejected or cancelled. | API | Matches Q5. |
| <a id="r8"></a>R8 | Only employees can submit requests; managers can only decide them. | API (role check) and UI | Matches Q8. |
| R9 | Requests are only accepted for dates within 2026 or 2027, as covered by the seeded holiday list; other dates are rejected with a clear message. | API and UI | Matches Q9. |
| R10 | Half days are supported only as a single-day request (morning or afternoon) and count as 0.5 of a working day; balances are tracked in half-day steps. | UI, API and DB | Matches Q7 and Q10; the balance column must hold 0.5 steps. |
| R11 | An employee can edit their own request only while it is pending. An edit is validated like a new request and the reserved balance is adjusted. | API and UI | Matches Q11. |
| R12 | Managers can see pending requests and a history of decided (approved or rejected) requests. | API and UI | Matches Q12. |
| R13 | Employees may cancel only their own pending requests; decided and cancelled requests are terminal. | API and UI | Matches Q1 and the required lifecycle. |
| R14 | Each approval or rejection records the deciding manager and the decision timestamp. | API and DB | Supports a durable, traceable outcome. |
| <a id="r15"></a>R15 | Employees may access only their own requests. | API and UI | Enforces separation between employees. |
| R16 | Reject requests containing zero working days. | API and UI | Matches Q13 and D19. |
| R17 | Reject cross-calendar-year requests. When balances are delivered, maintain one allocation per employee, leave type and year, without accrual or carry-over. | API, UI and DB (balance uniqueness) | Matches Q14 and D20. |
| R18 | All leave mutations shall acquire the same employee-level database row lock within a transaction before validating and updating requests or balances. | API and DB | [D21](#d21); prevents concurrent overlaps and overspending across leave types. |
| R19 | Each successful request mutation increments its version. A manager decision must include the reviewed version; a mismatch returns HTTP 409 without changing data. | API, UI and DB | [D22](#d22); prevents stale decisions. |
| R20 | Leave and holiday dates use date-only values; timestamps are stored in UTC. Past-date validation and displayed timestamps use Indian/Mauritius. | API, UI and DB | [D23](#d23); avoids timezone-dependent date errors. |

### 3.5 Priorities

| Priority | Items |
|---|---|
| Must have | Sign in; employee submits a request; manager approves or rejects; employee sees the saved outcome later; local Docker startup; cancel a pending request; record who decided and when; weekend working-day count |
| Should have | Leave balance, then public-holiday exclusion, in that order of importance; manager history of decided requests; high-risk automated API tests and lightweight performance checks. Mandatory quality and manual QA requirements remain Must. |
| Could have | Editing pending requests, then half days; these are the first to cut if time runs short. |
| Future ideas (not committed) | Email notification of a decision; manager views the leave history of a selected employee. Track separately in [section 8](#future-ideas). |

### 3.6 Risks

Risk ratings are qualitative planning estimates (not measured probabilities). Deliver a working core cross-role journey before optional features ([D32](#d32)). Revisit risks during delivery and record actual defects in [section 10](#10-defects-fixes-and-retests).

| ID | Risk | Likelihood | Impact | Mitigation / verification |
|---|---|---|---|---|
| <a id="k1"></a>K1 | Time runs out | High | High | Deliver Must-have requirements first; defer optional scope explicitly. See [priorities](#35-priorities). |
| <a id="k2"></a>K2 | Docker setup fails on a clean checkout | Medium | High | Establish Compose early; repeat the clean-clone check ([QA26](#qa26)). The [candidate persistence check](#candidate-manual-qa--data-persistence) passed for non-destructive restart and down/up ([QA9](#qa9)); volume loss and backup/restore were not tested. |
| <a id="k3"></a>K3 | Authentication or authorization vulnerabilities | Medium | High | Enforce backend role and ownership checks, secure cookies and CSRF protection; see [authentication sub-risks](#k3--authentication-and-authorization) and [NFR-04](#nfr-04). |
| <a id="k4"></a>K4 | Concurrent requests corrupt balances or create overlaps | Medium | High | Use transactions and employee-level locks ([D21](#d21), [QA20](#qa20), [QA39](#qa39)). |
| K5 | Manager decides on stale request details | Medium | High | Require the reviewed version and return HTTP 409 on conflict ([D22](#d22), [QA24](#qa24), [QA29](#qa29)). |
| <a id="k6"></a>K6 | Incorrect holiday calculations | Medium | Medium | Verify official holiday dates and test supported years and boundaries ([QA21](#qa21), [QA22](#qa22)). |
| K7 | Incorrect annual allocations | Medium | High | Verify the statutory source; document simplified eligibility and yearly allocation assumptions ([3.3](#33-assumptions), [QA38](#qa38)). |
| <a id="k8"></a>K8 | Unfamiliar libraries slow delivery | Medium | Medium | Use familiar C# and React foundations; time-box learning and minimise dependencies ([D24](#d24), [D26](#d26)). |
| <a id="k9"></a>K9 | Insufficient QA time | Medium | High | Test incrementally and reserve a final QA block; prioritise mandatory manual QA ([3.7](#37-verification-plan)). |
| <a id="k10"></a>K10 | Documentation diverges from implementation | Medium | High | Keep requirement and QA IDs linked; review diagrams, shipped rules, evidence and setup before submission ([QA32](#qa32)). |
| <a id="k11"></a>K11 | AI-generated code is poorly understood | Medium | High | Review generated changes, explain key flows and practise a small change; record AI contributions and checks ([section 12](#12-effort-and-ai-record)). |

#### K3 — Authentication and authorization

These sub-risks cover [authentication (#8)](#issue-8-authentication-verification), [employee leave endpoints (#9)](#issue-9-employee-request-verification), [manager endpoints (#10)](#issue-10-manager-endpoint-verification) and [#12 evidence](#issue-12-frontend-authentication-verification). Ratings refer to the assessment environment. Role checks and endpoint ownership are distinct controls.

| ID | Risk | Likelihood/impact | Mitigation and residual risk | Traceability | Status |
|---|---|---|---|---|---|
| <a id="k3-1"></a>K3.1 | Self-issued JWTs | Low/High | Keep local assessment design; production should use OAuth/OIDC. Accepted assessment trade-off. | [D11](#d11), [D17](#d17); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA10](#qa10), [QA28](#qa28) | Accepted assessment trade-off |
| <a id="k3-2"></a>K3.2 | Insecure HTTP or unusable local cookies | Medium/High | Secure by default; explicit loopback-only HTTP exception. Local HTTP is not production-safe. | [D47](#d47), [D49](#d49); [FR-01](#fr-01), [NFR-02](#nfr-02), [NFR-04](#nfr-04); [QA26](#qa26), [QA34](#qa34) | Verified: local HTTP and production-mode HTTPS integration |
| <a id="k3-3"></a>K3.3 | Bearer-header fallback | Medium/High | Read only the cookie; test header-only requests. No alternate credential transport. | [D46](#d46), [D47](#d47); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA34](#qa34) | Verified: cookie-only HTTP tests |
| <a id="k3-4"></a>K3.4 | Expired JWT accepted within clock skew | Medium/High | Enforce UTC expiry with no grace; test exact boundary. Hosts still need synchronized clocks. | [D16](#d16), [D47](#d47); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA10](#qa10), [QA34](#qa34) | Verified: before, at and after expiry |
| <a id="k3-5"></a>K3.5 | CSRF and authentication error precedence | Medium/High | Check Origin/header before authentication; reject without mutation. This does not defend against trusted-origin XSS. | [D46](#d46), [D48](#d48); [FR-01](#fr-01), [NFR-04](#nfr-04), [NFR-12](#nfr-12); [QA35](#qa35), [QA45](#qa45) | Verified: login/logout and test mutation |
| <a id="k3-6"></a>K3.6 | Copied token remains usable after logout | Low/High | Delete the matching cookie and bound lifetime. Replay until expiry is accepted under D16. | [D16](#d16), [D47](#d47); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA34](#qa34) | Verified deletion; accepted replay window |
| <a id="k3-7"></a>K3.7 | Stale role claims | Low/High | Compare current-user role with database role on bootstrap. Other endpoints can still trust stale claims until expiry. | [D11](#d11), [D16](#d16), [D42](#d42); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA4](#qa4), [QA34](#qa34) | Verified bootstrap in #8; accepted stateless window. #9 rejects stale Employee claims on POST by checking the locked role; read-side window verified and retained. #10 rejects stale Manager claims on reads and decisions. |
| <a id="k3-8"></a>K3.8 | Cookies shared across ports on a host | Medium/Medium | Use consistent hostname/scheme, `/api` path and loopback-only bindings. Path and port do not isolate cookies. | [D46](#d46), [D47](#d47), [D49](#d49); [FR-01](#fr-01), [NFR-02](#nfr-02), [NFR-04](#nfr-04); [QA26](#qa26), [QA34](#qa34), [QA35](#qa35) | Verified loopback and browser transport; shared host scope remains. The [candidate same-profile browser check](#candidate-manual-qa--multi-tab-authentication) passed ([QA48](#qa48)); this does not verify direct API authorization or remove the cross-tab revalidation risk. |
| <a id="k3-9"></a>K3.9 | Public demo credentials and repeated guesses | Medium/High | Local synthetic users only; generic failures. Production must not reuse seeded demo accounts; throttling deferred. | [D17](#d17), [D49](#d49); [FR-01](#fr-01), [NFR-02](#nfr-02), [NFR-04](#nfr-04); [QA10](#qa10), [QA28](#qa28) | Verified seeding and generic errors; throttling deferred |
| <a id="k3-10"></a>K3.10 | Cross-employee disclosure | Medium/High | Apply the JWT subject predicate in every employee read; make missing and foreign IDs indistinguishable. Future endpoints must apply their own ownership checks. | [D11](#d11), [D37](#d37), [D42](#d42), [D45](#d45); [FR-03](#fr-03), [NFR-04](#nfr-04), [R15](#r15); [QA5](#qa5) | Implemented and verified by isolated API/DB tests and direct API calls |
| <a id="k3-11"></a>K3.11 | Client-controlled business fields | Medium/High | Reject unmapped submission properties; construct the entity from the verified subject and server values. Future DTO changes need the same checks. | [D26](#d26), [D42](#d42), [D43](#d43); [FR-02](#fr-02), [NFR-04](#nfr-04), [NFR-07](#nfr-07); [R8](#r8), R19; [QA1](#qa1), [QA7](#qa7), [QA45](#qa45) | Implemented and verified by overposting tests and saved-row comparison |

Related delivery controls: [K1](#k1) limits #8 to backend auth; [K2](#k2) covers reviewer key setup and Compose startup; [K8](#k8) favours framework primitives; [K9](#k9) pairs changes with incremental tests; [K10](#k10) reconciles contracts and evidence here; [K11](#k11) records AI contributions and interview rationale.

**#12 risk review:** [K3](#k3) mitigated for the tested authentication UI, not closed. See [#12 evidence](#issue-12-frontend-authentication-verification) for cookie lifecycle (K3.2–4, K3.6–8), exact-origin CORS/CSRF (K3.5, K3.8) and generic failures (K3.9). Browser role checks support [R1](#r1) and [R8](#r8); API policies and [R15](#r15) ownership remain authoritative. No change to replay, shared-host, XSS or stale-claim exposure. [K10](#k10) mitigated for this increment by reconciling setup, F1/F7 and evidence; final documentation and full workflow QA remain open.

**#13 risk review** ([#13 evidence](#issue-13-employee-frontend-verification)): [K3](#k3) (K3.4–5, K3.8, K3.10–11) — role guard, identity-keyed views, aborted stale reads, immediate reauthentication on 401 and a three-field POST support server authorization. Cookies remain shared across ports; use separate profiles. Already rendered data can lag another tab’s session change until revalidation. [K4.1](#k4-1) — disable duplicate submits and never replay an ambiguous write automatically. A refresh can race a still-running transaction; this is not an idempotency guarantee. [K6.1](#k6-1) — compare ISO dates to Mauritius today and display saved days, not an estimate; device-clock drift remains possible. [K9](#k9) — sampled keyboard and width checks are not a full accessibility audit. [K1](#k1), [K10](#k10), [K11](#k11) — keep adjacent work separate, record actual browser coverage and retain candidate review.

**#14 risk review** ([#14 evidence](#issue-14-manager-frontend-verification)): [K3](#k3) (K3.4–5, K3.7–8, K3.10–11) — the existing role guard and identity-keyed layout isolate the queue. Reads are cancelled on view changes; POSTs carry the reviewed version and only a rejection adds a reason. The API still enforces access. Shared-host cookies, cross-tab revalidation delay and the [accepted replay window](#k3-6) remain. K5 and [K4.1](#k4-1) — a confirmed decision uses the opened detail, not the list or a later refetch. The dialog blocks repeat actions during the write. A conflict or uncertain outcome discards confirmation and reloads the queue; another POST requires fresh detail and explicit confirmation. A read may race a late commit; the server lock and version check, not the disabled button, prevent two decisions. [K6.1](#k6-1) — render persisted days and ISO dates, with Mauritius timestamps. [K9](#k9) — keyboard and contrast samples, not an accessibility audit. [K1](#k1), [K10](#k10), [K11](#k11) — keep history and balance work separate, retain evidence and require candidate review.

**#15 risk review** ([evidence](#issue-15-cancellation-verification)). [K3](#k3), [K3.10](#k3-10), [K3.11](#k3-11): policy, CSRF, owner predicate and strict DTO prevent cross-employee writes and client-selected business fields. Existing cookie and role-drift limitations remain. [K4](#k4), [K4.1](#k4-1): all writers lock the same employee first; a waiting submission sees a committed cancellation, but a submission checked first still conflicts. The three-second command timeout remains; direct SQL can bypass this protocol. K5: stale managers cannot overwrite cancellation, or vice versa. An uncertain POST may commit after a recovery read, so even a freshly displayed Pending action still requires confirmation and a server-side version check.

#### Issue #9 transaction and date sub-risks

| ID | Risk | Likelihood/impact | Mitigation and residual risk | Traceability | Status |
|---|---|---|---|---|---|
| <a id="k4-1"></a>K4.1 | Lock timeout or partial failure (under [K4](#k4)) | Medium/High | Keep transactions short; keep the three-second command timeout; roll back on failure, do not blindly retry, and distinguish conflicts from infrastructure errors. Sustained contention can still return 500. Direct DB writes or a future writer skipping the shared employee lock can bypass overlap protection. | [D21](#d21), [D29](#d29), [D33](#d33); [NFR-05](#nfr-05), [NFR-12](#nfr-12); R5, R18; [QA33](#qa33), [QA39](#qa39), [QA45](#qa45) | Implemented and verified: coordinated lock wait, timeout, injected write failure and subsequent successful requests |
| <a id="k6-1"></a>K6.1 | Incorrect weekday or business-date calculation (related to [K6](#k6); holiday risk unchanged) | Medium/High | Use a pure weekday calculator, a Mauritius business date from the injected clock and reject infinity sentinels. The app still depends on timezone data; holiday-aware counts are not delivered. | [D19](#d19), [D20](#d20), [D23](#d23), [D43](#d43); [FR-07](#fr-07), [NFR-07](#nfr-07); R6, R16, R17, R20; [QA16](#qa16), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) | Implemented and verified: weekday, boundary, controlled-clock and persisted-date tests |

For #9, [K1](#k1) tracks scope pressure from neighboring issues (see the #18 clarification below). [K10](#k10) covers drift between the tracker, this README and local guidance: the repository-level instruction/context files were absent, so the available global instructions, historical context and approved design informed delivery. No historically removed files were restored. Parent risk titles and ratings are unchanged; [K5](#36-risks) was unverified at the end of #9.

**#10 risk review** ([evidence](#issue-10-manager-endpoint-verification)): K3.3–K3.5, K3.7 and K3.10–K3.11 were checked on manager routes (FR-01/03/04, NFR-04, D42, D46–D49, R1/R15, QA4/5/34/35). K4 and K4.1: decisions and submissions queued on the same employee; timeout and injected failure left the original row intact (R5/R18, D21, QA17/39/45). K5: a stale Pending version and competing decisions returned 409 without overwriting the winner (FR-04/05, NFR-05, D22, R19, QA8/24/29). UI recovery and balance checks are not verified. K1/K9/K10/K11: keep history and balances out of #10, separate direct API evidence from browser QA, document the #16 boundary and review the [decision service](./backend/Leave/LeaveRequestService.cs) against F3. Candidate review and final handover remain open (QA31/32/42).

### 3.7 Verification plan

Manual QA is mandatory; automated API testing is a Should-have supplement, not a replacement. Follow [D33](#d33), [D34](#d34) and the [QA record](#9-qa-record). Test incrementally as each capability is integrated, then run a final regression pass on the delivered scope. Use synthetic data, record the commit and environment, and verify persisted state rather than relying only on the UI.

#### Automated API integration tests

Use xUnit, ASP.NET Core `WebApplicationFactory` and PostgreSQL Testcontainers against a disposable real PostgreSQL database, separate from the normal application database. Use migrations and controlled test fixtures; isolate or reset test state between scenarios. Use controlled dates for boundary tests. Do not substitute an in-memory provider for PostgreSQL-specific concurrency checks. No arbitrary coverage percentage is required; frontend verification remains manual for this assessment.

| Priority | Automated coverage | Related QA |
|---|---|---|
| High | Authentication, role and ownership checks, cookie lifecycle and server-side CSRF checks | [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA10](#qa10), [QA11](#qa11), [QA15](#qa15), [QA34](#qa34), [QA35](#qa35) |
| High | Submission, rejection validation, terminal transitions and competing decisions | [QA1](#qa1), [QA8](#qa8), [QA13](#qa13), [QA29](#qa29) |
| High | Concurrent overlaps, date validation, working-day calculation and business-date boundaries | [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA39](#qa39), [QA40](#qa40) |
| If delivered | Balance reservation/restoration, yearly isolation, holidays, editing and half days | [QA19](#qa19), [QA20](#qa20), [QA21](#qa21), [QA22](#qa22), [QA23](#qa23), [QA24](#qa24), [QA25](#qa25), [QA38](#qa38) |

Record the actual automated command, outcomes and omissions in [QA33](#qa33) and the [setup guide](#tests). Verify exact test package versions and Docker access during initialisation. Automated tests do not satisfy the required browser/API/database manual journey on their own.

#### Manual verification and regression

| Layer | Planned checks | Proposed tools |
|---|---|---|
| Frontend | Sign in as each role; submit, approve, reject and revisit saved outcomes; check validation, navigation, feedback, error recovery and accessibility. | Chrome or Edge and browser developer tools |
| API | Exercise valid and invalid calls, authorization, ownership, validation, terminal transitions and competing operations directly. Use separate cookie jars per role and the required Origin/custom header on unsafe requests; check CORS and CSRF ([QA34](#qa34), [QA35](#qa35)). | Postman, curl or VS Code REST Client |
| Database | Inspect stored requests, decision metadata, any implemented allocations and persistence after a non-destructive restart. | PostgreSQL `psql` |
| Diagnostics and performance | Inspect safe correlated logs; if performance testing is delivered, run the agreed local workload. | Docker Compose logs; k6 and browser developer tools (proposed) |

Record scenario/preconditions, steps/test data, expected and actual results, Pass/Fail/Not tested and evidence in [section 9](#9-qa-record). Use screenshots, sanitised API responses, database observations or reproducible commands; never capture credentials, tokens or real personal data. Document defects, fixes and observed retests in [section 10](#10-defects-fixes-and-retests). Reserve time for final regression, a clean checkout ([QA26](#qa26)) and the handover review ([QA32](#qa32)). Keep mandatory checks ahead of optional work.

#### Definition of Done

Task-level criteria ([D35](#d35)): complete each applicable check before moving an issue to Done. For a documentation-only task, code and runtime checks may be inapplicable; explain any omitted checks in the issue.

- [ ] Acceptance criteria are satisfied, with relevant FR/NFR and QA IDs referenced.
- [ ] Code is reviewed and understood; relevant tests are executed and observed results recorded.
- [ ] Authorization and validation are checked where applicable.
- [ ] Documentation and diagrams are updated where affected.
- [ ] Changes are committed with a meaningful message; issue and project status are updated.

These are a reusable task template, not the status of a particular issue. The assessment-level checks are in [submission readiness](#submission-readiness).

### 3.8 Changes to the plan

| Date | What changed | Why |
|---|---|---|
| 2026-12-17 | Confirmed frontend choices (D12–D14). | Completed the first planning round. |
| 2026-12-17 | Confirmed authentication choices (D15–D17). | Completed the second planning round. |
| 2026-12-17 | Confirmed holiday coverage, zero-working-day validation and yearly allocations (D18–D20). | Resolved business-rule edge cases during planning round 3. |
| 2026-12-17 | Confirmed concurrency and date/time conventions ([D21](#d21)–[D23](#d23)). | Resolved data integrity risks during planning round 4. |
| 2026-12-17 | Confirmed supported technology versions, strict TypeScript and simple layered backend architecture ([D24](#d24)–[D26](#d26)). | Reduce setup uncertainty and keep the implementation maintainable. |
| 2026-12-17 | Confirmed measurable performance goals, accessibility criteria and error handling/logging ([D27](#d27)–[D29](#d29)). | Make quality expectations verifiable without expanding the core workflow. |
| 2026-12-17 | Confirmed role-specific dashboards, feedback and risk-driven delivery ([D30](#d30)–[D32](#d32)); recorded employee-specific manager history as a future idea. | Complete the planned journey and manage delivery risk without expanding scope. |
| 2026-12-17 | Confirmed automated and manual verification, completion criteria and a flexible 24-hour budget ([D33](#d33)–[D36](#d36)). | Conclude written planning with a risk-based QA strategy and protect mandatory delivery and evidence time. |
| 2026-12-17 | Removed the standalone state diagram from the design deliverables ([#4](https://github.com/aspyring/leave/issues/4#event-39762720395)); began the [use case model](#131-use-case-diagram). | Candidate requested a smaller diagram set. Lifecycle rules and QA remain unchanged. |
| 2026-12-17 | Clarified the [use case actors](#131-use-case-diagram): Guest signs in; authenticated Employee and Manager sign out and access their permitted workflows. | Make the unauthenticated entry point explicit without adding a database role or changing the agreed scope. |
| 2026-12-17 | Began the [ER model](#132-entity-relationship-diagram) after the use case review. | Derive the proposed schema from the agreed requirements before implementation. |
| 2026-12-17 | Confirmed ER design choices [D37](#d37)–[D41](#d41); drafted the [class diagram](#133-class-diagram). | Resolve schema choices and translate the approved ER model into backend responsibilities before implementation. Class design was pending review at this point. |
| 2026-12-18 | Confirmed class design choices [D42](#d42)–[D45](#d45); drafted the [data flow diagram](#134-data-flow-diagram). | Fix backend responsibility boundaries and review authentication transport before implementation. DFD transport choices remained proposed at this point. |
| 2026-12-18 | Confirmed direct browser-to-API transport, API-owned JWT cookie, CSRF checks and loopback port exposure ([D46](#d46)–[D49](#d49)); concluded system design. | Preserve separate frontend and backend without a forwarding layer; keep PostgreSQL private and make direct API QA reproducible. |
| 2026-12-18 | Clarified [#10](#manager-requests-api) and #16 delivery order without changing D1–D49. | Persist mandatory decision fields now; verify who/when on the outcome view separately. Pending detail does not introduce FR-10 history. |

### 3.9 Requirements

These requirements define the planned scope, not completed functionality. The assessment brief is the source of mandatory delivery constraints; the [open questions](#32-open-questions-and-my-answers), [assumptions](#33-assumptions), [proposed rules](#34-proposed-rules) and [decision log](#4-decision-log) define the candidate's product choices. See [3.5 Priorities](#35-priorities) for the delivery order.

**Priority:** Must = essential; Should = deliver after the essential workflow; Could = first to defer if time is limited. Numbers in parentheses preserve the agreed order for balance, holidays, editing and half days. Requirements for deferred features apply only if those features are delivered. Every requirement has planned acceptance checks and links to the [QA record](#9-qa-record); a link is not evidence of a passing test.

#### Functional requirements

| ID | Priority | Source | Requirement | Acceptance criteria | Verification |
|---|---|---|---|---|---|
| <a id="fr-01"></a>FR-01 | Must | Brief §5; [D11](#d11) | The system shall allow unauthenticated users to access sign-in and authenticate seeded employees and managers before granting access to protected workflows. Authenticated users shall be able to sign out. | A guest can access login without a session; a valid login per role grants the correct dashboard; invalid credentials leave the user unauthenticated; anonymous access to protected workflows is rejected; logout and expiry return the browser to login. | [QA6](#qa6), [QA10](#qa10), [QA34](#qa34), [QA48](#qa48) |
| <a id="fr-02"></a>FR-02 | Must | Brief §1, §5; [R3](#34-proposed-rules), [R8](#34-proposed-rules) | The system shall allow an employee to submit a leave request for one leave type and a valid date range, initially in Pending status. | A valid submission is stored and displayed; a manager cannot submit. | [QA1](#qa1), [QA7](#qa7), [QA11](#qa11) |
| <a id="fr-03"></a>FR-03 | Must | Brief §1, §5; [R15](#34-proposed-rules) | The system shall allow employees to view only their own requests and saved outcomes. | After signing in again, the owner sees the decision; another employee cannot retrieve the request. | [QA2](#qa2), [QA3](#qa3), [QA5](#qa5) |
| <a id="fr-04"></a>FR-04 | Must | Brief §1; [R1](#34-proposed-rules); [A2](#33-assumptions) | The system shall allow managers to view the shared pending queue and approve or reject pending requests. | A manager can decide requests from either employee; employees cannot decide; repeat decisions are blocked. | [QA2](#qa2), [QA3](#qa3), [QA4](#qa4), [QA8](#qa8), [QA12](#qa12) |
| <a id="fr-05"></a>FR-05 | Must | [R2](#34-proposed-rules), [R14](#34-proposed-rules) | The system shall require a non-blank rejection reason and persist the deciding manager and timestamp for every decision. | Blank rejection is blocked; the reason and decision metadata persist. | [QA3](#qa3), [QA13](#qa13), [QA14](#qa14) |
| <a id="fr-06"></a>FR-06 | Must | [Q1](#32-open-questions-and-my-answers); [R13](#34-proposed-rules) | The system shall allow an employee to cancel only their own pending request. | Cancellation succeeds for the owner while pending; other users and terminal requests are blocked. | [QA15](#qa15) |
| <a id="fr-07"></a>FR-07 | Must | [Q2](#32-open-questions-and-my-answers), [Q3](#32-open-questions-and-my-answers); [R5](#34-proposed-rules), [R6](#34-proposed-rules), [R16](#34-proposed-rules), [R17](#34-proposed-rules); [D19–D20](#4-decision-log); [D23](#d23) | The system shall reject invalid or past-starting (relative to Mauritius business date) date ranges and overlapping pending or approved requests for the same employee, and exclude weekends from the day count; reject zero-working-day and cross-calendar-year requests. | Invalid dates, active overlaps, zero-working-day and cross-year requests are rejected; a Friday–Monday range counts as two days when neither is a holiday. | [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| <a id="fr-08"></a>FR-08 | Should (1) | [Q5](#32-open-questions-and-my-answers); [R3](#34-proposed-rules), [R4](#34-proposed-rules), [R7](#34-proposed-rules); [A1](#33-assumptions); [D5](#d5), [D20](#d20); [R17](#34-proposed-rules) | The system shall maintain separate annual and sick leave balances per employee and calendar year, without accrual or carry-over, reserve days on submission, retain the reservation on approval and restore it on rejection or cancellation. | Each supported year has independent seeded balances of 22 and 15 days respectively (subject to A1 verification); insufficient balance is rejected; restoration occurs exactly once. | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) |
| <a id="fr-09"></a>FR-09 | Should (2) | [R6](#34-proposed-rules), [R9](#34-proposed-rules); [A3](#33-assumptions); [D4](#d4), [D6](#d6), [D18](#d18) | The system shall exclude seeded Mauritian public holidays and reject date ranges outside 2026 and 2027. | A seeded weekday holiday in each supported year is excluded; an unsupported year is rejected clearly. | [QA21](#qa21), [QA22](#qa22) |
| <a id="fr-10"></a>FR-10 | Should | [Q12](#32-open-questions-and-my-answers); [R12](#34-proposed-rules) | The system shall allow managers to view approved and rejected request history. | Decided requests leave the pending queue and appear in history. | [QA12](#qa12) |
| <a id="fr-11"></a>FR-11 | Could (3) | [Q11](#32-open-questions-and-my-answers); [R11](#34-proposed-rules); [D9](#d9) | The system shall allow employees to edit their own pending requests, revalidate the changes and adjust any existing reservation. | Valid edits persist; invalid edits leave the request and balance unchanged; other owners and terminal requests are blocked. | [QA23](#qa23), [QA24](#qa24) |
| <a id="fr-12"></a>FR-12 | Could (4) | [Q7](#32-open-questions-and-my-answers), [Q10](#32-open-questions-and-my-answers); [R10](#34-proposed-rules); [D7](#d7), [D8](#d8) | The system shall support single-day morning or afternoon leave in 0.5-day increments. | Opposite halves may coexist; matching halves or a full day overlap; half-day multi-date or non-working-day requests are rejected. | [QA25](#qa25) |

#### Non-functional requirements

| ID | Priority | Source | Requirement | Acceptance criteria | Verification |
|---|---|---|---|---|---|
| <a id="nfr-01"></a>NFR-01 | Must | Brief §4; [D1](#d1); [D26](#d26); [D42](#d42)–[D45](#d45); [D46](#d46) | The application shall use separate Next.js frontend and ASP.NET Core API services with PostgreSQL as the durable data store; backend controllers, services and EF Core shall have separate responsibilities. The browser shall call ASP.NET Core directly, with no Next.js forwarding or business logic. | A complete browser-to-API-to-database workflow is verified. The code review confirms the agreed layer boundaries. | [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA9](#qa9), [QA42](#qa42) |
| <a id="nfr-02"></a>NFR-02 | Must | Brief §4, §10; [D24](#d24), [D25](#d25), [D49](#d49) | The repository shall provide separate Dockerfiles, root compose.yaml, example configuration, migrations and repeatable synthetic seed data for at least two employees and one manager; compatible versions shall be pinned and strict TypeScript enabled. Frontend and API host ports shall be loopback-only; PostgreSQL shall have no published host port. | A clean clone starts using the documented commands; restart/reseed does not duplicate users or reset existing data; dependency and type checks pass. | [QA26](#qa26), [QA27](#qa27), [QA41](#qa41) |
| <a id="nfr-03"></a>NFR-03 | Must | Brief §4; [R14](#34-proposed-rules) | Normal container restarts shall preserve users, requests, decisions and any implemented balances. | Restart without removing volumes and compare stored records. | [QA9](#qa9): [agent regression](#mandatory-mvp-regression) and [candidate persistence check](#candidate-manual-qa--data-persistence) |
| <a id="nfr-04"></a>NFR-04 | Must | Brief §5; [R1](#34-proposed-rules), [R8](#34-proposed-rules), [R15](#34-proposed-rules); [D11](#d11); [D46](#d46)–[D49](#d49) | The API shall enforce authentication, role and ownership checks independently of the UI; credentials and secrets shall be protected. JWTs shall not be exposed to browser JavaScript; ASP.NET Core shall manage the JWT cookie, restrict credentialed CORS to the exact configured frontend origin, and reject unsafe requests without the exact trusted Origin and required custom header (including sign-in and sign-out). | Anonymous and invalid/expired-token calls to protected resources, wrong-role calls and cross-owner calls fail; sign-in remains accessible to guests. Inspect password hashing, cookie flags, CORS, CSRF rejection without mutation, and repository configuration. | [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA10](#qa10), [QA11](#qa11), [QA15](#qa15), [QA28](#qa28), [QA34](#qa34), [QA35](#qa35); [QA48](#qa48) (browser UI only) |
| <a id="nfr-05"></a>NFR-05 | Must | Brief §6; [D21](#d21), [D22](#d22) | The API shall enforce validation and atomic state transitions using employee-level row locks and request version checks, preventing conflicting or repeated decisions and, when balances are implemented, overspending or duplicate restoration. | Concurrent decisions or submissions cannot corrupt state or create active overlaps; stale decisions return HTTP 409; failed updates do not change persisted data. | [QA8](#qa8), [QA20](#qa20), [QA24](#qa24), [QA29](#qa29), [QA39](#qa39) |
| <a id="nfr-06"></a>NFR-06 | Must | Brief §6; [D28](#d28), [D30](#d30), [D31](#d31) | The interface shall be desktop-first and responsive across desktop and tablet widths, with selected WCAG 2.2 AA accessibility criteria, role-specific dashboards with a shared layout, inline validation, success toasts, persistent errors, confirmation dialogs for terminal actions and loading/empty states. | Both roles can navigate by keyboard; focus is visible, labels are associated with inputs, contrast meets applicable AA criteria, statuses are not colour-only, errors identify fields, and dialogs manage focus. Check desktop and tablet layouts, role-specific navigation, safe retry, disabled duplicate-submit controls during mutations and conflict/session-expiry recovery. Full WCAG compliance is not claimed. | [QA30](#qa30), [QA44](#qa44), [QA46](#qa46), [QA47](#qa47) |
| <a id="nfr-07"></a>NFR-07 | Must | Brief §6, §8; [D23](#d23) | UI, API and database behaviour shall remain consistent, with the API authoritative for access, validation, day counts and saved outcomes; use date-only leave dates and UTC timestamps displayed in Mauritius time. | Compare displayed values and statuses with API responses and persisted records. | [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA7](#qa7), [QA18](#qa18), [QA40](#qa40) |
| <a id="nfr-08"></a>NFR-08 | Must | Brief §7, §10; [D32](#d32), [D35](#d35) | The delivery shall be traceable through risk-driven ordered tasks, dated progress evidence, incremental commits and at least one reviewed and merged pull request. | Inspect the linked board, initial and progress evidence, commit history, PR validation, task completion evidence, and evidence that future ideas and deferred scope are tracked separately. | [QA31](#qa31) |
| <a id="nfr-09"></a>NFR-09 | Must | Brief §8, §10; [D34](#d34), [D35](#d35), [D36](#d36) | The root README shall document setup, decisions, executed manual QA, defects, retests, limitations, effort and AI contributions, and link supporting evidence. | Review the README and evidence against the submission readiness checklist; verify setup from a clean clone, record incremental and final manual QA, and distinguish actual effort from the planning budget and untested work. | [QA26](#qa26), [QA32](#qa32) |
| <a id="nfr-10"></a>NFR-10 | Should | [D10](#d10), [D33](#d33); Brief §9 | High-risk API rules should have repeatable integration tests using xUnit, WebApplicationFactory and real PostgreSQL Testcontainers; frontend QA remains manual. | Run the documented test command against isolated PostgreSQL fixtures; record observed results and disclose omitted coverage. See [automated API integration tests](#automated-api-integration-tests). | [QA33](#qa33) |
| <a id="nfr-11"></a>NFR-11 | Should | [D27](#d27) | The application should respond promptly under lightweight local load. | After startup, with 1,000 leave requests and 10 concurrent authenticated users, target API p95 at or below 500 ms, typical page loading within 2 seconds and no unexpected server errors. Record machine, workload and measurement method. | [QA43](#qa43) |
| <a id="nfr-12"></a>NFR-12 | Must | [D29](#d29) | The API shall use centralised exception handling, consistent ProblemDetails responses and structured ILogger console logging with request correlation identifiers; the UI shall show actionable errors without exposing stack traces. | Verify expected HTTP statuses and inspect Docker logs for startup, migration/seed failure, authentication failure, submission, decision, conflict and unexpected exception events; no passwords, JWTs or sensitive leave reasons appear in logs. | [QA45](#qa45) |

#### Scope boundaries and open decisions

- Email notifications and employee-specific manager leave history remain [future ideas](#future-ideas), not committed requirements. General manager decision history remains FR-10 (Should). Deployment, a separate mobile experience and a custom design system are not required by the brief.
- The statutory basis for seeded balances and the official holiday dates/source remain unverified (2026 and 2027 are confirmed); see [assumptions](#33-assumptions). These are exercise rules, not a claim of legal compliance.
- Supported major versions are confirmed in [D24](#d24); exact compatible patch versions and Docker image tags remain to be verified and pinned during initialisation. Concurrency and date/time conventions are confirmed in [D21](#d21), [D22](#d22) and [D23](#d23). Zero-working-day and cross-year requests are rejected (D19–D20). Yearly allocations apply if the balance feature is delivered; holiday-year coverage applies if holiday exclusion is delivered. Implementation clarification: if balances are delivered without holidays, only years with seeded allocations have a balance available (2026 and 2027 are planned); requests without an allocation must not be silently accepted or invent an allocation. Existing feature priorities remain unchanged.
- Exact test dependency versions, test commands and performance measurement workload/tools must be verified during implementation and QA. Automated API testing is Should-have; manual QA is mandatory.
- Local performance targets are confirmed as Should-have in [NFR-11](#nfr-11); they are not a production SLA. No availability percentage is specified.
- If a feature is deferred, update the [plan changes](#38-changes-to-the-plan), [decision log](#4-decision-log), [shipped rules](#7-rules-and-assumptions) and [status and limitations](#11-status-and-limitations). Do not mark its QA as passed.

---

**Issue #9 scope clarification (2026-12-18):** [#9](https://github.com/aspyring/leave/issues/9) implements authoritative backend weekday counts (FR-07, R6), because the request is stored with its duration. [#18](https://github.com/aspyring/leave/issues/18) retains frontend calculation, API/UI consistency and full [QA18](#qa18). No change to D1–D49, issue state or feature priorities.

## 4. Decision log

<!-- Material choices only. Use the compact table for small decisions. For a bigger one, add a full entry below the table (template provided). -->

| ID | Date | Decision | Alternatives considered | Rationale | User impact | Verification |
|---|---|---|---|---|---|---|
| <a id="d1"></a>D1 | 2026-12-17 | Backend: ASP.NET Core (C#). Frontend: Next.js with React. | Django (Python) for the backend; Vite + React for the frontend | I can explain and change this stack live; Django was new to me and learning it would cost time inside a 7-day window | None directly; affects delivery speed and reliability | Verify Docker Compose startup from a clean checkout ([QA26](#qa26)); not yet executed |
| <a id="d2"></a>D2 | 2026-12-17 | Two leave types: annual (22 days) and sick (15 days), based on the Workers' Rights Act 2019 as amended | One generic leave type; invented amounts | Provisional figures for a Mauritian workplace; primary-source verification remains open (A1) | Employees see a separate balance for each type | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d3"></a>D3 | 2026-12-17 | Any manager can decide any pending request | Only the employee's assigned manager decides | Simplest model: one shared review queue | Managers see every pending request | Verify access rules in [QA4](#qa4) and [QA12](#qa12) |
| <a id="d4"></a>D4 | 2026-12-17 | Day count excludes weekends and Mauritian public holidays | Weekends only | Days taken reflect the working days actually missed | A request spanning a holiday uses fewer days; needs a seeded holiday list | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d5"></a>D5 | 2026-12-17 | Balance is reserved when a request is submitted and restored on rejection or cancellation | Deduct only when approved | Two pending requests cannot overspend the same balance | The balance drops as soon as a request is submitted | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d6"></a>D6 | 2026-12-17 | Only accept dates inside the years that have seeded public holidays | Count weekends only outside those years | The day count is never silently wrong | A request far in the future is rejected with a clear message | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d7"></a>D7 | 2026-12-17 | Half days are supported (0.5 of a working day) | Full days only | Closer to how leave is actually taken | Balances move in half-day steps; overlap checks work at half-day level | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d8"></a>D8 | 2026-12-17 | Half days only as single-day requests (morning or afternoon) | Half days at the start or end of a multi-day range | Simpler day count and overlap rules | A multi-day request always covers whole days | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d9"></a>D9 | 2026-12-17 | Employees can edit a request while it is pending | Cancel and resubmit only | Fixing a mistake takes one step | Edits are re-validated and the reserved balance is adjusted | To be covered by QA scenarios in [section 9](#9-qa-record) |
| <a id="d10"></a>D10 | 2026-12-17 | Manual QA plus a few automated API tests | Manual QA only | Manual QA proves the whole journey; automated tests re-run the riskiest rules after each change | None directly; protects reliability | Test results recorded in [section 9](#9-qa-record) |
| <a id="d11"></a>D11 | 2026-12-17 | Sign-in with API-issued JWTs; final cookie transport in [D47](#d47) | Traditional cookie-based server session | Stateless API that is easy to test directly | Users sign in again when the token expires, about 1 hour after signing in | To be covered by QA scenarios in [section 9](#9-qa-record) (anonymous, wrong role, invalid token) |
| <a id="d12"></a>D12 | 2026-12-17 | Use Next.js App Router | Pages Router | Shared layouts and conventional routing for a new Next.js application | Consistent navigation across role-specific screens | [QA26](#qa26); inspect route structure |
| <a id="d13"></a>D13 | 2026-12-17 | Use Tailwind CSS and shadcn/ui | Tailwind alone; Material UI; Bootstrap | Reusable, customisable components reduce UI development effort | Consistent interface and keyboard-accessible controls, subject to testing | [QA30](#qa30) |
| <a id="d14"></a>D14 | 2026-12-17 | Use React state and Context only | TanStack Query; Redux Toolkit | Keeps dependencies and state management simple for the limited scope | Loading, error and post-mutation refresh states must be managed explicitly | [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA30](#qa30) |
| <a id="d15"></a>D15 | 2026-12-17 | Store JWT in an HttpOnly cookie; ownership and transport finalised in [D46](#d46)–[D48](#d48) | React memory; sessionStorage; localStorage | Prevent direct JavaScript access to the token; protect cookie-authenticated mutations against CSRF | Session survives page refresh | [QA34](#qa34), [QA35](#qa35) |
| <a id="d16"></a>D16 | 2026-12-17 | One-hour JWT; no refresh token | Refresh tokens; longer expiry | Limit token lifetime and session complexity | Reauthentication on expiry; logout clears cookie but does not revoke a copied token | [QA10](#qa10), [QA34](#qa34) |
| <a id="d17"></a>D17 | 2026-12-17 | ASP.NET Core `PasswordHasher<TUser>` | BCrypt; Argon2id | Built-in salted, versioned password hashing | No plaintext passwords persisted | [QA28](#qa28) |
| <a id="d18"></a>D18 | 2026-12-17 | Seed Mauritian public holidays for 2026 and 2027 | 2027 only; dynamic holiday API | Covers the current and following calendar year without an external runtime dependency | Unsupported years are rejected when holiday support is delivered | [QA21](#qa21), [QA22](#qa22) |
| <a id="d19"></a>D19 | 2026-12-17 | Reject zero-working-day requests | Allow zero-day requests | Avoids meaningless leave requests | Clear validation feedback for non-working-day ranges | [QA36](#qa36) |
| <a id="d20"></a>D20 | 2026-12-17 | Separate yearly balances; reject cross-year requests; no accrual or carry-over | Single balance; split cross-year deductions; full accrual | Keeps allocations independent and avoids complex accounting | Employees submit separate requests for each year | [QA37](#qa37), [QA38](#qa38) |
| <a id="d21"></a>D21 | 2026-12-17 | PostgreSQL transactions with employee-level row locking for all leave mutations | Optimistic concurrency alone; serializable transactions | Serialises overlap and balance checks across leave types and years | Concurrent invalid requests are rejected without partial changes | [QA20](#qa20), [QA29](#qa29), [QA39](#qa39) |
| <a id="d22"></a>D22 | 2026-12-17 | Request version checking; HTTP 409 on stale decisions | Approve latest details; remove editing | Ensures managers decide the version they reviewed | Manager must reload and review changed details | [QA24](#qa24), [QA29](#qa29) |
| <a id="d23"></a>D23 | 2026-12-17 | C# DateOnly and PostgreSQL date for leave/holiday dates; UTC timestamps; Indian/Mauritius business timezone | UTC business date; datetime for leave dates | Avoids calendar-date conversion errors | Consistent local date validation and timestamp display | [QA40](#qa40) |
| <a id="d24"></a>D24 | 2026-12-17 | .NET 10 LTS, ASP.NET Core 10, C# 14, EF Core 10, Npgsql EF Core provider 10, Node.js 24 LTS, Next.js 16.x, React 19.x, Tailwind CSS 4.x, compatible stable shadcn/ui components, PostgreSQL 18.x and modern Docker Compose (v2 or v5); pin compatible patch versions during initialisation. | PostgreSQL 17; custom version selection | Supported stack with reproducible dependencies. | Consistent reviewer setup. | [QA26](#qa26), [QA41](#qa41) |
| <a id="d25"></a>D25 | 2026-12-17 | TypeScript with strict mode. | JavaScript; non-strict TypeScript | Explicit API contracts and safer refactoring. | Fewer avoidable integration errors. | [QA41](#qa41) |
| <a id="d26"></a>D26 | 2026-12-17 | Simple layered backend: controllers, services and EF Core; DTOs, entities and dependency injection. | Clean Architecture; Vertical Slice Architecture | Clear responsibilities without unnecessary abstractions for the assessment scope. | Easier maintenance and diagnosis. | [QA42](#qa42) |
| <a id="d27"></a>D27 | 2026-12-17 | Lightweight measurable local performance targets as Should-have. | Qualitative checks only; mandatory formal load testing | Verifiable responsiveness without enterprise infrastructure. | Target responsive screens and API calls under modest load. | [QA43](#qa43) |
| <a id="d28"></a>D28 | 2026-12-17 | Desktop-first responsive design with selected WCAG 2.2 AA criteria. | Desktop-only; full mobile experience | Supports the brief's keyboard and desktop requirements without claiming full compliance. | Clear, accessible controls and feedback at desktop and tablet widths. | [QA30](#qa30), [QA44](#qa44) |
| <a id="d29"></a>D29 | 2026-12-17 | Centralised exception handling, ProblemDetails and structured ILogger console logging with correlation identifiers. | Basic handling; Serilog | Consistent errors and diagnostic evidence using built-in tooling. | Actionable feedback without sensitive information or stack traces. | [QA45](#qa45) |
| <a id="d30"></a>D30 | 2026-12-17 | Role-specific dashboards with shared layout and focused request views. | Separate pages with sidebar navigation; single-page dashboards with modal forms | Keeps the core tasks discoverable without unnecessary administration screens. | Each role lands on relevant actions, with optional views only when delivered. | [QA46](#qa46) |
| <a id="d31"></a>D31 | 2026-12-17 | Inline validation, success toasts, persistent errors and confirmation dialogs for terminal actions. | Inline feedback only; confirm rejection and cancellation only | Makes outcomes clear and reduces accidental terminal changes. | Users receive actionable feedback and must review changed requests before deciding again. | [QA47](#qa47), [QA44](#qa44), [QA45](#qa45) |
| <a id="d32"></a>D32 | 2026-12-17 | Risk-driven incremental delivery with an expanded risk register. | Critical risks only | Protects mandatory workflow and QA time; makes mitigations explicit. | A coherent core journey takes precedence over optional features. | [3.6 Risks](#36-risks), [QA31](#qa31), [QA32](#qa32) |
| <a id="d33"></a>D33 | 2026-12-17 | xUnit, WebApplicationFactory and PostgreSQL Testcontainers; manual frontend QA. | Dedicated PostgreSQL test database; Playwright; manual QA only | A real PostgreSQL instance exercises transaction, locking and persistence behaviour; prioritise high-risk rules. | Improves regression protection without a separate automated browser suite. | [QA33](#qa33), [QA29](#qa29), [QA39](#qa39) |
| <a id="d34"></a>D34 | 2026-12-17 | Incremental frontend, API and database manual QA with a final regression pass. | Concentrate QA at the end | Exposes integration defects earlier and provides end-to-end evidence required by the brief. | More reliable cross-role workflows and failure recovery. | [3.7](#37-verification-plan), [QA32](#qa32) |
| <a id="d35"></a>D35 | 2026-12-17 | Task-level Definition of Done and submission readiness checklist. | Submission checklist only | Makes completion evidence explicit throughout delivery, not just at handover. | Reduces incomplete or unverified functionality. | [Definition of Done](#definition-of-done), [QA31](#qa31), [QA32](#qa32) |
| <a id="d36"></a>D36 | 2026-12-17 | Flexible 24-hour planning budget; record actual effort separately. | No fixed budget; custom allocation | Protects time for design, core delivery, QA and handover within the seven-calendar-day submission window. | Optional features can be deferred to protect the complete core journey. | [Planning budget](#planning-budget), [QA32](#qa32) |
| <a id="d37"></a>D37 | 2026-12-17 | Generated bigint account and request primary keys; email login identifier | UUIDs; username | Simple relational identifiers and familiar sign-in | Users sign in by email; identifiers are not treated as access controls | [QA10](#qa10), [QA5](#qa5), [QA27](#qa27) |
| <a id="d38"></a>D38 | 2026-12-17 | Separate leave-type reference table | Enum only | Stable codes and explicit relationships | Annual and sick leave are identifiable choices | [QA1](#qa1), [QA19](#qa19) (conditional balance) |
| <a id="d39"></a>D39 | 2026-12-17 | Store final decision metadata directly on leave request | Separate decisions table | One final manager decision per request | Saved outcome and manager/timestamp are retrievable | [QA2](#qa2), [QA3](#qa3), [QA14](#qa14) |
| <a id="d40"></a>D40 | 2026-12-17 | Store allocated and remaining days per employee, leave type and year when balances are delivered | Derive remaining dynamically | Explicit balance reads and atomic reservation updates | Yearly available balance reflects active requests | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) |
| <a id="d41"></a>D41 | 2026-12-17 | Compare inclusive calendar date ranges for active overlaps, retaining opposite single-day half exception | Compare working-day periods only | Simpler and predictable overlap validation | Shared non-working dates also conflict; compatible opposite halves remain allowed | [QA17](#qa17), [QA25](#qa25), [QA39](#qa39) |
| <a id="d42"></a>D42 | 2026-12-18 | Separate authentication, employee and manager controllers; use a shared LeaveRequestService for both roles | Combined leave controller; separate role-specific services | Clear HTTP role boundaries without duplicating business rules | Consistent workflows and access checks | [QA4](#qa4), [QA5](#qa5), [QA42](#qa42) |
| <a id="d43"></a>D43 | 2026-12-18 | Use a separate pure LeaveCalculator class | Embed calculations in request service | Isolate deterministic date and overlap logic for testing | Consistent working-day calculations | [QA17](#qa17), [QA18](#qa18), [QA21](#qa21), [QA25](#qa25) |
| <a id="d44"></a>D44 | 2026-12-18 | Conditional LeaveBalanceService shares the request service's scoped DbContext and transaction; no independent commit | Balance logic inside request service | Separate balance responsibilities while preserving atomicity | No partial reservations or duplicate restorations | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38), [QA42](#qa42) |
| <a id="d45"></a>D45 | 2026-12-18 | Use EF Core DbContext directly in services without generic repositories | Generic repository abstraction | EF Core already provides persistence and change tracking; keep the design simple | Easier maintenance and explanation | [QA42](#qa42) |
| <a id="d46"></a>D46 | 2026-12-18 | Browser calls ASP.NET Core directly using credentialed CORS; no forwarding layer, BFF or reverse proxy | Next.js Route Handlers; reverse proxy | Explicit frontend/API separation and fewer application layers | Browser can call the API directly; only the backend owns authentication and business rules | [QA1](#qa1), [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) |
| <a id="d47"></a>D47 | 2026-12-18 | ASP.NET Core sets and clears a host-only HttpOnly JWT cookie, SameSite=Lax, Path=/api, Secure over HTTPS, explicit local HTTP exception only | SameSite=Strict; JavaScript-accessible token storage | Keep JWT out of JavaScript while retaining the session across page reloads within its one-hour lifetime | Login survives page reload; logout clears cookie, not copied JWTs | [QA10](#qa10), [QA34](#qa34) |
| <a id="d48"></a>D48 | 2026-12-18 | ASP.NET Core requires exact configured Origin and a custom header for unsafe browser requests, including sign-in and sign-out | Signed session-bound double-submit token | Prevent cross-site mutations without a separate token store; CORS alone is not CSRF protection | Legitimate requests succeed; forged or incomplete requests are rejected | [QA35](#qa35), [QA45](#qa45) |
| <a id="d49"></a>D49 | 2026-12-18 | Publish frontend and API ports on loopback only; PostgreSQL has no published host port | Frontend-only exposure with proxy; all-interface bindings | Direct browser access and reviewer API tests without normal LAN exposure | Both application services accessible locally; database inspected inside Compose | [QA26](#qa26), [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) |

<!--
Full-entry template:

### D4: Title
- Context: what problem this decision addresses
- Options: what else was possible, with trade-offs
- Decision and rationale:
- User impact:
- How it was verified:
- Revisited? (date and what changed)
-->

---

## 5. Framework and technology choices

| Layer | Choice | Why | Trade-off |
|---|---|---|---|
| Backend API | ASP.NET Core 10 (.NET 10 LTS, C# 14) | I already know C#, so I can explain and change the code confidently. ASP.NET Core has built-in authentication, authorization policies and EF Core migrations. | Not the company's Django stack; the brief makes its use optional. |
| Frontend | Next.js 16.x, React 19.x, Node.js 24 LTS (App Router; [D12](#d12)) | Matches the frontend stack named in the brief, and I can already build in it. | Next.js provides UI and routing only; browser-side requests call the separate API directly with credentialed CORS ([D46](#d46)). |
| UI styling | Tailwind CSS 4.x and compatible stable shadcn/ui components ([D13](#d13)) | Reusable, customisable components. | Accessibility still requires verification. |
| Frontend state | React state and Context ([D14](#d14)) | Sufficient for the planned scope without an additional state library. | Explicitly manage API loading, errors and data refresh after mutations. |
| Database | PostgreSQL 18.x (required) | Durable relational storage and transaction support. | Requires a persistent volume and migrations. |
| Authentication | API-issued JWT in an ASP.NET Core-managed HttpOnly cookie | Stateless token validation; no JavaScript token storage | One-hour expiry, no refresh; logout clears the cookie but copied tokens remain valid until expiry. SameSite=Lax, host-only, Path=/api, Secure over HTTPS; explicit local HTTP exception only. Exact-origin and custom-header CSRF checks in the API. See [D15](#d15)–[D17](#d17), [D46](#d46)–[D48](#d48). |
| Containers | Modern Docker Compose (v2 or v5; required) | Reproducible local orchestration. | Exact tested versions must be recorded. |
| ORM / migrations | EF Core 10 and Npgsql EF Core provider 10 | Compatible with the selected backend runtime and PostgreSQL. | Verify provider compatibility before pinning. |
| Frontend language | Strict TypeScript ([D25](#d25)) | Explicit types for API contracts and UI state. | Requires type definitions and compile-time checks. |
| Backend structure | Simple layered architecture ([D26](#d26)) | Controllers handle HTTP; services own business rules and transactions; EF Core handles persistence. | Avoid extra projects or a generic repository unless justified. |
| Error handling and logging | ASP.NET Core ProblemDetails and ILogger ([D29](#d29)) | Centralised exception handling, structured console logs and correlation identifiers. | No external logging infrastructure. |
| Automated API tests | xUnit, WebApplicationFactory and PostgreSQL Testcontainers ([D33](#d33)) | Tests the actual API and PostgreSQL-specific integrity rules. | Requires Docker and isolated test fixtures; exact package versions to be verified. |

Pin compatible dependency versions and Docker image tags during initialisation; commit the applicable lockfiles. Do not use floating `latest` image tags. Verify the actual versions and builds in [QA41](#qa41) and the architectural boundaries in [QA42](#qa42).

---

## 6. The journey

**Employee submission, cancellation, manager review and saved outcomes are implemented.** See the [journey map](#31-journey-map), [requirements](#39-requirements) and [QA record](#9-qa-record).

### Employee

The [employee interface](#try-the-employee-interface) uses focused views within `/employee`. Users see only their own requests, newest first. The API supplies the duration, status and decision data; manager names are not in the employee contract. Switching views or reloading discards unsaved form input.

### Manager

After signing in, the manager lands on the [shared pending review queue](./frontend/src/components/manager-dashboard.tsx), oldest first. Each row identifies the employee by display name and ID and includes the request number. They open request details, review the current version and confirm approval or rejection; rejection requires a non-blank reason. The queue refreshes after a successful decision. If a request has changed, the manager must reload and review the new details before confirming again. General approved/rejected history is a Should-have feature; employee-specific history is a [future idea](#future-ideas), not part of this workflow.

### Screens

| Screen | Who | Purpose | Planned states / feedback |
|---|---|---|---|
| Login | Guest (unauthenticated user) | Authenticate and redirect by role | Submitting, invalid credentials, session-expiry explanation |
| Employee dashboard / my requests | Employee | View own requests and start a request | Loading, empty, persistent error, text status, refresh after submission |
| New request | Employee | Submit full-day Annual or Sick leave | Inline validation, submitting, success toast, persistent API errors |
| Request details | Employee | See dates, stored duration, outcome and applicable reason; cancel only while Pending | Loading, error, refresh, confirmation, saved status, return to list |
| Manager dashboard / review queue | Manager | View shared pending requests | Loading, empty, error, refresh after decision |
| Decision details | Manager | Review request, approve or reject | Required rejection reason, confirmation, submitting, conflict/review again, success or persistent error |
| Decision history (Should) | Manager | Review approved and rejected requests | Loading, empty, error; saved decision metadata |

Shared feedback: disable mutation controls while submitting; use field-associated validation, success toasts and persistent actionable failures. Only retry when safe. On session expiry, return to login with an explanation. Terminal changes (approval, rejection, cancellation) require confirmation; dismissing the dialog does not mutate data. Verify via [QA46](#qa46) and [QA47](#qa47).

---

## 7. Rules and assumptions

The [planned rules](#34-proposed-rules) and [requirements](#39-requirements) are not evidence of implementation. Populate this table only after inspecting the implementation; link the actual QA scenario and record its observed result in the [QA record](#9-qa-record).

<!-- The rules and assumptions you actually shipped. Link each to the QA scenario that tests it. -->

| ID | Rule or assumption | Enforced where | Tested by (QA ID) |
|---|---|---|---|
| R1 | Any manager may review and decide a Pending request from either employee. No manager history. | Protected UI, API role and current-manager checks | [QA4](#qa4), [QA8](#qa8), [QA12](#qa12) |
| R2 | Rejection requires a non-blank, NUL-free reason. The API trims it. | Confirmation dialog, API and database constraints | [QA3](#qa3), [QA13](#qa13) |
| R5, R13, R15, R18–19 | Only the owner can cancel Pending leave. Keep the terminal row, release the dates and exclude it from manager review. | [Confirmation](./frontend/src/components/cancellation-dialog.tsx), [service](./backend/Leave/LeaveRequestService.cs) and PostgreSQL | [QA15](#qa15), [QA17](#qa17), [#15 evidence](#issue-15-cancellation-verification) |
| R14, R18, R19 (decisions) | Check the reviewed version under the employee lock. Commit the manager ID, timestamp, outcome and version increment together. | [UI](./frontend/src/components/decision-dialog.tsx), [API](./backend/Leave/LeaveRequestService.cs) and PostgreSQL | [QA14](#qa14), [QA29](#qa29), [#14 evidence](#issue-14-manager-frontend-verification) |
| R3 (leave type only) | Validate the Annual/Sick reference code; no balance check yet. | Submission API and FK | [QA1](#qa1), [QA7](#qa7) |
| R5, R6, R16, R17, R20 | Reject past, overlapping active, zero-weekday and cross-year requests; use Mauritius business date, date-only values and UTC timestamps. Weekends excluded; public holidays are not. | Submission API and database constraints | [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| R8, R15 | Only employees can use employee endpoints, and only their own requests are returned. | API policy and owner-scoped queries | [QA5](#qa5), [QA11](#qa11) |
| R18, R19 (creation) | Acquire employee lock before authoritative validation; atomically create Pending at version 1. | Submission API and PostgreSQL | [QA1](#qa1), [QA39](#qa39) |

---

## 8. Task tracking and evidence

**Tracker:** [Leave Management System](https://github.com/users/aspyring/projects/2) (access may be restricted). [Issue list](https://github.com/aspyring/leave/issues?q=is%3Aissue).

GitHub CLI confirmed [#12](https://github.com/aspyring/leave/issues/12) requires guest redirection and role-specific navigation. Its dependencies [#6](https://github.com/aspyring/leave/issues/6) and [#8](https://github.com/aspyring/leave/issues/8) were closed. See the board and dated evidence in this section.

GitHub CLI confirmed [#13](https://github.com/aspyring/leave/issues/13) depends on closed #9 and #12 (merged via #29 and #31; manager API via #30). Completion means seeing the saved outcome and any rejection reason after signing in again. [#18](https://github.com/aspyring/leave/issues/18) depends on #9 and checks Friday–Monday = two days in API and UI. #13 renders persisted `daysTaken` only. See [#18 verification](#issue-18-working-day-consistency) for the subsequent preview and QA18 sign-off. No issue or board changes.

GitHub CLI confirmed [#14](https://github.com/aspyring/leave/issues/14): approve and reject in the browser and let the employee see the result. Dependencies #10 and #12 merged via #30 and #31; #13 merged via #32. [#16](https://github.com/aspyring/leave/issues/16) was reserved at that point for who/when presentation and verification for **both** roles. The employee sees an ID and time, not a manager name. The pending-only manager API does not return terminal details. No issue or board changes.

Each task is a GitHub issue with an outcome, a completion check and dependencies. The board moves issues through Planned, In progress and Done. Extra ideas are issues labelled `idea`, plus `implemented` or `not-implemented`. Reference the applicable requirement and QA IDs in each issue; apply the [Definition of Done](#definition-of-done) before closing it. Record actual issue links, board snapshots and PR evidence as work proceeds.

### Future ideas

The following ideas are outside the committed assessment scope. Create separate GitHub issues, add them to the project backlog, label them `idea` and `not-implemented`, and link the issues here when created. Only IDEA-01 was found in the issue list on 2026-12-18.

| ID | Idea / outcome | Dependencies | Status / issue |
|---|---|---|---|
| IDEA-01 | Notify employees by email when a decision is made. | [FR-04](#fr-04), [FR-05](#fr-05) | Not implemented; [#26](https://github.com/aspyring/leave/issues/26) |
| IDEA-02 | Allow a manager to select an employee and view that employee's leave request history. Search and filters by status, type or year are optional proposals, not confirmed requirements. | [FR-01](#fr-01), [FR-04](#fr-04), [FR-10](#fr-10), [NFR-04](#nfr-04) | Not implemented; issue link pending |

For IDEA-02, a future completion check is that an authorised manager sees only the selected employee's correct history and unauthorised callers cannot access it. Keep the feature deferred unless explicitly brought into scope.

### Dated evidence

| Date | What it shows | Link |
|---|---|---|
| Committed 2026-12-18 | Planning state (#4 in progress, #6 still Todo); capture date not established | [Board image](./docs/evidence/github-projects-board.jpg) |
| 2026-12-18 | Implementation progress (not a board screenshot) | [Manager API merge](https://github.com/aspyring/leave/pull/30), [browser evidence](#issue-14-manager-frontend-verification) |
| Pending | Final board snapshot | #25 |

### Pull request

| PR | What changed | Validation evidence |
|---|---|---|
| [#27](https://github.com/aspyring/leave/pull/27) | Schema and seed, merged 25077d8 | PR links [database checks](#issue-7-database-verification). |
| [#28](https://github.com/aspyring/leave/pull/28) | Authentication, merged c1fc432 | PR reports 42 tests; [original results](#issue-8-authentication-verification). |

[Main history](https://github.com/aspyring/leave/commits/main/) inspected 2026-12-18: #6 landed directly (f522e86); #7–10 via PRs #27–30, #12–16 via #31–35, #18 via #36. All are ancestors of or equal to 74b97ea. [#11](https://github.com/aspyring/leave/issues/11) is closed and cites #28/#27. Both are described, validated and merged; no explicit self-review record found in merged PR descriptions, comments or reviews. Candidate confirmation still needed.

Open issues: #17 is Should, not a mandatory balance prerequisite. #19 includes mandatory feedback and keyboard checks but also depends on #17. #20–21 cover QA and retests; #22–23 final documentation and actual effort; #24 final clean checkout after #21/#22; #25 snapshot/submission; #26 deferred idea. This intermediate regression does not close those tasks or change the board.

---

## 9. QA record

Use the [requirements](#39-requirements) for acceptance criteria and the [verification plan](#37-verification-plan) for the test approach. Execute applicable checks incrementally, then repeat the core workflow and affected scenarios in a final regression pass. Record the tested commit, environment, date, observed results and evidence. Rows linked to [MVP](#mandatory-mvp-regression) describe the 2026-12-18 agent run, including rerun automated tests. Conditional checks apply only where delivered; see the explicit exclusions. Historical evidence remains below the matrix.

**Result definitions:** Pass = observed behaviour matches the expected result; Fail = observed behaviour differs; Not tested = not executed. If a feature is deferred, retain Not tested for its unexecuted scenarios, state why in Actual result and link the scope decision in [3.8](#38-changes-to-the-plan). For a mixed mandatory/optional scenario, record individual sub-check results and explicitly identify unexecuted optional checks; never imply that a deferred check passed. Manual QA is mandatory even if the automated suite passes.

<!-- Starter scenarios: edit them to match your own rules and add scenarios from your decisions and risks. Result is pass, fail or not tested. Link evidence (screenshots, API responses) from docs/evidence/. -->

| ID | Scenario / preconditions | Steps / test data | Expected result | Actual result | Result | Evidence |
|---|---|---|---|---|---|---|
| <a id="qa1"></a>QA1 | Employee submits a valid request | Sign in as Employee 1 and submit a valid future request. | Pending request saved and shown in the employee's list | Employee 1 saved Annual #1 and Sick #2 as Pending. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa2"></a>QA2 | Manager approves a pending request | Sign in as manager; approve the request; sign out and sign in as its owner. | Status Approved saved; employee sees it after signing in again | Owner signed back in; Approved #1, manager 3 and local time matched SQL. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa3"></a>QA3 | Manager rejects a pending request | Reject a second pending request with a reason; sign in as its owner. | Status Rejected with the reason saved and visible to the employee | Owner signed back in; Rejected #2 and trimmed reason matched SQL. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa4"></a>QA4 | Employee tries to approve or reject (direct API call) | Call the decision endpoint with an employee session cookie and valid CSRF Origin/header. | Forbidden; request status unchanged | Employee approval and rejection returned 403. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa5"></a>QA5 | Employee reads another employee's request (direct API call) | Use Employee 2 session cookie to retrieve Employee 1 request. | Forbidden or not found; no data returned | Employee 2 initially saw an empty list; foreign detail returned 404. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa6"></a>QA6 | Call a protected endpoint without signing in | Open a protected browser route and call a protected API endpoint without a session or token. | Browser returns to login without exposing protected data; API returns 401 Unauthorized. | Both protected homes redirected guests; anonymous API reads returned 401. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa7"></a>QA7 | Invalid input (end before start, missing fields) | Submit missing fields and an end date before the start date. | Rejected with a clear message in the UI and an error from the API | Inline missing/backwards errors; API 400 for both. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa8"></a>QA8 | Decide a request that is already decided | Attempt a second decision on an approved or rejected request. | Blocked; status unchanged | Repeat approval #9 returned 409; terminal-state suite passed. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa9"></a>QA9 | Restart containers without deleting volumes | Run docker compose down and up without deleting volumes; compare records. | Users and requests still present | Agent: all seven requests, users and types matched full-row checksums across down/up. Candidate: existing requests and decision details were unchanged after restart and down/up; both roles still worked and the manager pending queue remained correct. | Pass | [Agent MVP regression](#mandatory-mvp-regression); [candidate persistence check](#candidate-manual-qa--data-persistence) |
| <a id="qa10"></a>QA10 | Authentication | With no existing session, open the login page and submit valid credentials for each seeded role; sign out between attempts. Try incorrect credentials and call a protected endpoint with invalid or expired JWT cookies. | Login is available to guests; valid credentials establish the correct role and dashboard; incorrect credentials leave the user unauthenticated; invalid or expired tokens do not grant protected access. | Guest, incorrect login, both roles and logout exercised. Invalid and expired JWT tests passed. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa11"></a>QA11 | Manager submits leave | Call the employee submission endpoint with a manager session cookie and valid CSRF Origin/header. | Access is denied; no request is stored. | Manager POST with trusted headers returned 403; no new request. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa12"></a>QA12 | Manager queue and history | Create requests as both employees; review as manager; decide one. | Both pending requests are visible; the decided request leaves the queue and, if history is delivered, appears there. | Manager saw #7 and #8 from different owners. Approving #8 left only #7. History deferred. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa13"></a>QA13 | Rejection reason | Attempt rejection with missing, empty and whitespace-only reasons. | API rejects each attempt; request remains Pending. | Missing, empty and whitespace reasons returned 400; whitespace also blocked in UI. Pending state checked by suite. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa14"></a>QA14 | Decision metadata | Approve and reject separate requests; inspect persisted data. | Correct manager identity and timestamp are stored for each decision. | Manager 3, UTC decision times and reasons matched both browser outcomes. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa15"></a>QA15 | Cancellation and ownership | Cancel own pending request; attempt cancellation by another employee and after a decision. | Only the owner of a pending request succeeds; terminal state remains unchanged. | Owner cancelled #3; foreign cancel 404 and Approved cancel 409. Terminal immutability suite passed. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa16"></a>QA16 | Past dates | Submit a request starting before the current application date. | Request is rejected without persistence. | Past date blocked inline and returned 400 without a new row. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa17"></a>QA17 | Overlaps | Submit overlapping pending and approved requests, including Friday–Sunday followed by Sunday–Monday (use working Friday and Monday); repeat against rejected/cancelled requests. See QA25 for half-day exceptions. | Active inclusive calendar-range overlaps are blocked even when only Sunday intersects; terminal rejected/cancelled requests do not block valid submissions. | Browser active overlap blocked and cancelled dates reusable. Suite covers inclusive Sunday, both active and both inactive states; no halves. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa18"></a>QA18 | Weekend calculation | Submit a Friday–Monday range without weekday holidays. | Two working days are calculated consistently by API and UI. | Annual 5–8 March 2027: two days in preview, saved views, API and SQL. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa19"></a>QA19 | Balance lifecycle | Inspect both seeded balances; submit, approve, reject and cancel separate requests; exceed available balance. | Correct type is reserved; approval does not deduct again; rejection/cancellation restores once; excess is rejected. | Deferred: FR-08 balances not delivered (#17). | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa20"></a>QA20 | Concurrent balance changes | Submit competing requests whose total exceeds the remaining balance; repeat restoration attempt. | No overspending or duplicate restoration; persisted balance is consistent. | Deferred: no balance operations to race (#17). | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa21"></a>QA21 | Public holiday | Use a range containing a seeded weekday holiday in each of 2026 and 2027; compare the seeded dates with the verified official source. | Holiday is excluded from the working-day total. | Deferred: FR-09 holiday data not delivered. | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa22"></a>QA22 | Unsupported holiday year | Submit requests in 2025 and 2028 (use a controlled clock where needed). | API rejects it with clear feedback. | Deferred: no FR-09 holiday coverage gate. | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa23"></a>QA23 | Pending edits | Edit own pending request dates/type; attempt edit of another owner or terminal request. | Only valid owner edits succeed; any reservation is adjusted correctly. | Deferred: FR-11 editing not delivered. | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa24"></a>QA24 | Invalid or stale edit | Submit an invalid edit; if editing is delivered, race an edit against a decision using stale request details. | Invalid changes are atomic; a stale decision returns HTTP 409, leaves the request unchanged and prompts a fresh review. | Stale decision tests and browser recovery after cancellation passed; no edit or edit race (FR-11). | Partial | [MVP](#mandatory-mvp-regression) |
| <a id="qa25"></a>QA25 | Half days | Submit AM and PM on one working date; duplicate AM; overlap a full day; try a multi-date or non-working-day half day. | Valid halves count as 0.5; invalid combinations are blocked. | Deferred: FR-12 half days not delivered. | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa26"></a>QA26 | Clean checkout | Clone into a new directory and follow setup instructions exactly; inspect Compose port bindings and database exposure. | All services start; migrations, seed accounts and documented URLs work; only frontend/API loopback ports are published and PostgreSQL has no host port. | Clean local clone, default URLs, loopback bindings, private DB, migrations and three logins verified. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa27"></a>QA27 | Repeatable seed | Restart or rerun the documented non-destructive seed process. | No duplicate accounts or overwritten existing requests/balances. | After restart, unchanged user, type and request checksums; balances not implemented. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa28"></a>QA28 | Credential and configuration review | Inspect password persistence, example configuration and tracked files. | Passwords are hashed; no real credentials or secrets are tracked. | PasswordHasher and hash-upgrade tests, distinct stored employee hashes, tracked example and ignored local config reviewed; no real credential identified in reviewed files. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa29"></a>QA29 | Concurrent decisions | Send competing approval and rejection calls for one pending request. | Only one succeeds; the competing stale decision returns HTTP 409; decision metadata and any balance remain consistent. | Direct approval won 200 vs rejection 409, one v2 decision. Coordinated two-reviewer test passed. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa30"></a>QA30 | Usability and accessibility | Use keyboard for both roles; exercise loading, empty lists, invalid input and API failure. | Controls remain accessible and feedback explains the state and next action. | Keyboard access, loading, empty lists, validation, queue failure and successful Refresh observed. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa31"></a>QA31 | Delivery traceability | Inspect tracker snapshots, task dependencies, task completion checks, commits and merged PR. | Required history and validation evidence are accessible. | Board, dependencies, initial image, commits and PR validation inspected. Capture date, progress/final board evidence and explicit self-review incomplete. | Partial | [MVP](#mandatory-mvp-regression) |
| <a id="qa32"></a>QA32 | Handover review | Review README against the [submission readiness](#submission-readiness) checklist, final regression results, defects, retests, actual effort, AI record and evidence. | Required sections are complete; claims match observations and links resolve. | Checklist reviewed. Candidate QA, time log, final diagrams, placeholders, evidence and final link review remain. | Partial | [MVP](#mandatory-mvp-regression) |
| <a id="qa33"></a>QA33 | Automated API integration checks (Should) | Run the documented xUnit/WebApplicationFactory suite against isolated PostgreSQL Testcontainers fixtures; record the command, commit, test counts and outcomes, including concurrent operations. | Applicable high-risk checks in [3.7](#automated-api-integration-tests) pass; any failed, deferred or omitted checks are disclosed. Manual QA is recorded separately. | Release 74b97ea: 159 passed, 0 failed or skipped. Includes PostgreSQL races and rollback. Optional rules deferred. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa34"></a>QA34 | Session lifecycle and cookie policy | Sign in from the trusted frontend using direct credentialed requests; inspect API Set-Cookie flags, reload, sign out and retry protected routes. Test controlled expired/invalid JWT cookies, direct API login with a cookie jar and no-store on authenticated responses. | API owns cookie issuance/deletion; host-only, HttpOnly, SameSite=Lax, Path=/api, expiry at most one hour; Secure over HTTPS, local HTTP exception only. Reload retains valid session; logout/expiry require sign-in. No JWT in browser JavaScript, storage, JSON bodies, URLs or logs. | Local cookie and storage checks, direct login, expiry, logout, no-store and HTTPS test-host checks passed. No deployed TLS check. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa35"></a>QA35 | Credentialed CORS and CSRF | Exercise trusted-origin OPTIONS preflight and legitimate login, mutation and logout using the required header. Try untrusted, missing, null and mismatched Origin, and missing/wrong header on unsafe requests (including login/logout); use direct API calls to verify server rejection independent of browser CORS. Inspect data before/after; verify GET/HEAD do not mutate business data. | Exact configured frontend origin is allowed with credentials; no wildcard credentialed access; preflight works without auth. Invalid unsafe requests return 403 without state change; trusted requests with valid credentials and required header succeed. | Trusted preflight and mutations worked. Invalid Origin/header combinations denied without change; GET and unsupported HEAD left list unchanged. Suite covers all write paths. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa36"></a>QA36 | Zero working days | Submit a weekend-only range; if holidays are delivered, submit a holiday-only range. | API rejects each request; no request or balance change is persisted. | Weekend-only rejected in browser and API without persistence; holiday-only deferred. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa37"></a>QA37 | Cross-year request | Submit a range from December 2026 to January 2027 using a controlled date before the start; repeat for an edit if delivered. | Clear rejection; no request or balance change is persisted. | Controlled backend test and direct Dec 2026–Jan 2027 submission rejected without persistence. Editing deferred. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa38"></a>QA38 | Yearly balance isolation | With balances delivered, inspect both years and types; submit, approve, reject and cancel requests in each year; rerun seeding. If editing is delivered, move a pending request to another supported year and test insufficient destination balance. | Only the relevant allocation changes; no carry-over or duplicate seed; a valid edit transfers the reservation atomically and an invalid edit leaves both allocations unchanged. | Deferred: no annual allocations (#17). | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa39"></a>QA39 | Concurrent overlapping requests | Submit simultaneous overlapping requests for the same employee using different leave types; inspect database state. | At most one succeeds; no active overlap or partial balance update is persisted. | Different types on 5 April: 201/409, one active row. Coordinated submission tests passed. No balances. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa40"></a>QA40 | Mauritius date boundary and timestamp display | Freeze the clock at 20:30 UTC (00:30 next day in Mauritius); submit requests for the previous and current Mauritius dates using working-day fixtures; inspect stored dates and decision timestamps. | Previous local date is rejected; valid current local date is accepted; leave dates remain unchanged, timestamps persist in UTC and display in Mauritius time. | Separate controlled API and UI clocks rejected 5 April and accepted 6 April. Stored date unchanged; UTC decision displayed at UTC+4. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa41"></a>QA41 | Version pinning and strict TypeScript | Inspect manifests, lockfiles, Docker image tags and TypeScript configuration; record runtime versions; run frontend type check and frontend/backend builds. | Compatible confirmed major versions are used; exact versions are recorded and pinned; no floating latest tags; strict type checking and builds succeed. | Reviewed locks, strict TS, .NET SDK 10.0.404 host / 10.0.405 image, ASP.NET runtime 10.0.16, PostgreSQL 18.7, Node 24.13.0, Next 16.5.3, React 19.3.1 and TS 5.9.3. Builds and checks passed. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa42"></a>QA42 | Layered backend review | Trace a request from controller through service to EF Core; inspect authorization, validation, transactions and DTO mapping. | HTTP concerns remain in the three role-separated controllers; the shared request service coordinates transactions, the calculator is pure, the optional balance helper uses the same scoped DbContext and transaction, and services use EF Core directly. No Next.js API forwarding, BFF, reverse proxy, authentication or core business rules; browser calls ASP.NET Core directly. | Traced three workflow controllers, role checks, DTO projections, shared transactional service, pure calculator, scoped EF and direct browser requests. No optional balance helper. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa43"></a>QA43 | Lightweight performance (Should) | Warm up local Compose; seed 1,000 synthetic requests; exercise representative API reads and writes with 10 concurrent authenticated users; time representative page loads. Record machine, workload, tool, sample count and timings. | API p95 at or below 500 ms; typical page loading within 2 seconds; no unexpected server errors. | Deferred Should workload (D27); no performance claim from regression timing. | Not tested | [Scope](#38-changes-to-the-plan) |
| <a id="qa44"></a>QA44 | Selected accessibility and responsive criteria | Inspect desktop/tablet layouts, keyboard traversal, visible focus, associated labels, contrast, text status indicators, error association and dialog focus. | Selected criteria in NFR-06 are met; no claim of full WCAG compliance. | Sampled keyboard, layouts, outlines, error links, dialogs, contrast and axe results; full state-by-state visual checks still open. | Partial | [MVP](#mandatory-mvp-regression) |
| <a id="qa45"></a>QA45 | Error contract and safe logging | Exercise invalid input, unauthenticated/forbidden access, absent resource, stale state and controlled unexpected error; inspect Docker logs and exercise relevant startup and failure events. | Appropriate 400/401/403/404/409/500 responses using ProblemDetails where applicable; actionable UI feedback, correlated structured logs, no exposed stack traces, credentials, JWTs or sensitive leave reasons. | ProblemDetails 400/401/403/404/409/500, failed startup, correlated logs, manager recovery and safe-error tests verified. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa46"></a>QA46 | Role-specific navigation and focused views | Sign in as both roles; inspect default dashboard and links; visit the other role's protected route; check optional screens only when delivered. | Each role lands on its permitted dashboard with shared layout and relevant actions; forbidden routes cannot reveal protected data; optional screens match delivered scope. | Each role restored its own dashboard on wrong-role navigation; no optional links. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa47"></a>QA47 | Action feedback and confirmation | Exercise valid and invalid submission, edit if delivered, approve, reject and cancel; dismiss then confirm each terminal dialog; simulate slow response, API failure, stale version and session expiry. | Field errors and persistent failures are actionable; success toast and refreshed data match persistence; pending mutation controls prevent duplicate clicks; dismissing confirmations causes no mutation; conflict prompts review again; expiry explains reauthentication. | Dismissed then confirmed all three actions; delayed submission, stale approval, API outage and browser expiry exercised. Editing deferred. | Pass | [MVP](#mandatory-mvp-regression) |
| <a id="qa48"></a>QA48 | Same-profile multi-tab authentication | Sign in as an employee in one tab. In another tab in the same browser profile, sign out and sign in as a manager, then return to the original tab. | The previous employee dashboard is no longer visible and the login page is displayed. | Candidate: the original tab showed the login page, with no stale employee dashboard visible. Direct API authorization was not exercised in this check. | Pass | [Candidate multi-tab check](#candidate-manual-qa--multi-tab-authentication) |

### Candidate-performed manual QA

**18 December 2026.** The candidate personally performed the two checks below. These results are separate from the agent-executed regression and historical verification.

#### Candidate manual QA — data persistence

**Pass** ([QA9](#qa9), [NFR-03](#nfr-03)). The candidate confirmed the running PostgreSQL container used the persistent named volume `leave_postgres-data`, ran `docker compose restart`, then ran `docker compose down` followed by `docker compose up -d`. Existing leave requests, statuses, durations, rejection reasons and decision timestamps remained unchanged. Employee and manager accounts remained functional, and the manager pending queue remained correct. No data loss was observed.

#### Candidate manual QA — multi-tab authentication

**Pass** ([QA48](#qa48), [FR-01](#fr-01), browser UI coverage related to [NFR-04](#nfr-04)). The candidate signed in as an employee in one tab, then signed out and signed in as a manager in another tab in the same browser profile. On returning to the original tab, the candidate saw the login page instead of the previous employee dashboard. No stale employee dashboard exposure was observed. Direct API authorization was not exercised during this check.

To test independent employee and manager sessions simultaneously, sign in as the employee in a normal browser window and as the manager in an Incognito window. This is a separate test setup, not part of the same-profile observation above.

### Mandatory MVP regression

**2026-12-18 · [74b97ea](https://github.com/aspyring/leave/commit/74b97ea) · Windows, Docker Desktop, Chromium.** The agent verified the remote main tip against origin/main and used that exact revision in a separate clone. All observations below are new unless labelled historical. The issue sections below retain the earlier runs; issue closure and screenshots alone are not test results. No candidate-performed QA or hours are inferred.

#### Must-have coverage

Issue numbers also identify the historical evidence sections (infrastructure for #6). QA numbers refer to the unchanged scenarios above. “Verified” covers shipped functionality only; the last column identifies remaining checks or exposure.

| Must | Implementation and issues | Rules / decisions | Regression and remaining risk |
|---|---|---|---|
| FR-01 | AuthController, AuthService, JWT cookie, AuthProvider and role homes #8/#12 | R8, D11, D15–17, D46–48 | Verified QA6/10/34/46 locally; K3 production transport not exercised live. |
| FR-02 | Leave form → EmployeeLeaveController → LeaveRequestService #9/#13/#18 | R3 type only, R8/18–20, D38/42/43 | Verified QA1/7/11/18; K4 applies to all future writers. |
| FR-03 | OwnRequests filter, employee list and detail #9/#13/#16 | R15, D37/39/42 | Verified QA2/3/5; K3.10 recheck on new read paths. |
| FR-04 | ManagerLeaveController, shared queue and decision dialog #10/#14 | R1/8/12/18/19, D3/21/22 | Verified QA2–4/8/12/29/47; K5, queue only. |
| FR-05 | Decision validation, request columns and shared details #10/#14/#16 | R2/14/20, D23/39 | Verified QA3/13/14; K5, manager confirmation is not durable history. |
| FR-06 | Owner cancel endpoint and confirmation #15 | R13/15/18/19, D21/22 | Verified QA15/17/47; K4/K5, no balance restoration yet. |
| FR-07 | LeaveCalculator, service validation, working-days preview #9/#13/#18 | R5/6/16/17/20, D19/20/23/41/43 | Verified QA7/16–18/36/37/40; K6.1, no holiday coverage. |
| NFR-01 | Browser API client, three workflow controllers, services, EF #6–10/#12–14 | R18, D1/26/42–46 | Verified QA1–3/9/42; K10, conditional services absent. |
| NFR-02 | Dockerfiles, Compose, migration, DatabaseSeed, locks #6/#7/#8 | D24/25/49 | Verified QA26/27/41; K2 repeat on final revision. |
| NFR-03 | Named PostgreSQL volume #6/#7/#10/#15/#16 | R14, D39 | Verified QA9; K2 no volume deletion or backup test. |
| NFR-04 | Auth middleware, policies, CSRF and owner predicates #8–10/#12/#15 | R1/8/15, D11/15–17/46–49 | Verified locally QA4–6/10/11/15/28/34/35; K3 residuals below. |
| NFR-05 | Transaction, employee FOR UPDATE and version check #9/#10/#15 | R18/19, D21/22 | Verified QA8/29/39 and rollback; K4/K5, QA20/24 deferred portions outstanding. |
| NFR-06 | Shared homes, forms, feedback and dialogs #12–16/#18/#19 | D12–14/28/30/31 | QA30/46/47 exercised; QA44 partial, K9 finish keyboard and visual checks. |
| NFR-07 | DateOnly, UTC, Mauritius formatter and saved DTOs #9/#10/#13–16/#18 | R6/14/20, D23/39/43 | QA1–3/7/18/40 verified in layers; K6.1 device time can differ. |
| NFR-08 | Board, issues, commits and PRs #3–5/#11/#25 | D32/35 | QA31 partial; K10 self-review evidence and final snapshot outstanding. |
| NFR-09 | This report and evidence #20–25 | D34–36 | QA26 verified; QA32 incomplete, K9–11 candidate QA, final documentation and actual effort outstanding. |
| NFR-12 | ApiExceptionHandler, ProblemDetails, ILogger and persistent errors #8–10/#12–15/#19 | D29/31 | QA45 verified locally; K3/K10 resample logs after changes. |

#### New execution evidence

- **Automation:** section 2 locked restores; `dotnet build backend/Leave.Api.csproj --no-restore -c Release` (0 warnings/errors); EF tool 10.0.15 reported no pending model changes. Section 2 Release test command: **159 passed, 0 failed, 0 skipped** (39 s, includes pure tests and isolated PostgreSQL Testcontainers). Includes invalid/expired credentials, policy and ownership, calendar intersections, competing writers, stale versions, timeouts and injected failed/suppressed writes with rollback and lock release. Frontend: clean npm install, **17 passed, 0 failed, 0 skipped**, zero-warning lint, strict typecheck and Next.js production build passed. Non-blocking ESLint 9 deprecation and Node module-type warning. Separate QA37 probe in the disposable clone: reran the invalid-input theory with its cross-year case set to 31 Dec 2026–4 Jan 2027 and clock at 18 Dec 2026 UTC (13/13, not additional suite coverage). Restored the fixture; no permanent test or app changes needed.
- **Agent Playwright, real services:** guest protected routes led to login, bad credentials showed a generic error, reload retained identity, wrong-role URLs returned to the correct home. Employee 2 initially saw an empty list while Employee 1 had a request. Signed out between roles for both journeys. Employee 1 submitted Annual 5–8 March 2027 (Fri–Mon, estimate and Pending **2**), manager approved #1, owner signed back in and saw Approved, manager 3, 19:32 Mauritius. Sick 9 March #2: whitespace blocked with linked error, manager rejected with “Synthetic cover unavailable”; owner signed back in and saw Rejected, trimmed reason, manager 3, 19:33. SQL/API: both version 2, 2.0/1.0 days, UTC 15:32:53/15:33:41, updated time equal to decision time, approval reason null.
- **Cancellation and conflicts:** dismissed each terminal confirmation before confirming. Employee 1 cancelled #3 (10 March), saw Cancelled, manager queue empty; same date resubmitted as Pending #4. While its approval dialog was open, owner cancelled via API. Stale confirmation prompted fresh review and returned to the empty queue. Both rows Cancelled v2 without decision metadata. A delayed submission (1.8 s) disabled submit; repeated Enter produced one POST and one Pending #7 v1. After restart the manager saw both employees (#7/#8), approved Employee 2’s #8 by keyboard and only #7 remained.
- **Feedback and access:** missing, backwards, past, weekend-only and overlapping dates produced actionable feedback. Observed loading, empty, saved and failed reads; aborted queue GET recovered on Refresh. Browser expiry test shortened only the test login cookie lifetime to 5 s; Refresh received a real 401, cleared the protected view and requested sign-in. Separate API tests cover the unmodified 60-minute JWT boundary. No JWT observed in sampled URLs, JSON or JS-visible cookies; both web storage areas empty. Authenticated responses no-store. Production test host checked HTTPS Secure issuance/deletion and HTTP refusal, not a deployed TLS site.
- **Accessibility samples:** 768/1440 px viewport checks, no document overflow on sampled views. Tab/Enter reached login, submission, queue, approval and sign-out; visible 2 px outlines, labelled controls, textual statuses, Escape restored each trigger. axe-core 4.14.1 reported no violations on login, employee list/invalid form, manager queue/review and three dialogs. Incomplete checks: dialog hidden-focus heuristic and login header contrast (computed foreground/base background 12.39:1). Not exhaustive control/state or assistive-technology coverage.
- **Agent direct HTTP and psql:** independent demo sessions. Anonymous reads 401, wrong-role writes 403, foreign read/cancel 404, terminal retries 409. Missing, malformed-range, past, weekend and cross-year submissions, server-owned fields and blank reasons returned 400. Trusted preflight 204 with exact origin and credentials. Missing, null, wrong-port or unrelated Origin and missing/wrong header denied login, creation and logout (403); authenticated GET still worked, HEAD 405, owner list unchanged. Integration tests cover decision/cancel CSRF and unchanged database rows.
- **Competing direct POSTs:** Employee 2 Annual/Sick on 5 April 2027 → 409/201, only Sick #5 stored. Approve/reject #5 → 200/409, Approved v2 manager 3, no reason. Approve/cancel #6 → 409/200, Cancelled v2, no decision fields. SQL confirmed one day each. Separate coordinated PostgreSQL tests cover both lock orders and independent reviewers; these direct calls alone do not prove ordering.
- **Time boundary:** backend test clock and, separately, browser clock fixed at 5 April 2027 20:30 UTC. Each rejected 5 April and accepted 6 April. Compose server kept real time: #9 stored 6 April unchanged, Approved v2, SQL/API 15:41:49 UTC shown as 19:41 Mauritius. No claim of a single synchronised browser/server clock.
- **Diagnostics:** observed correlated ProblemDetails 400/401/403/404/409/500. With only the isolated database stopped, a one-off backend aborted migration/seed startup, manager read showed refresh guidance and a direct 500 trace matched the container error. Refresh recovered after database start. Inspected startup, rejected login, submissions, decisions and conflict logs; no demo password, JWT or synthetic reason observed. Failure probes were intentional, not product defects.

#### Risk review and release gate

K1/K8: the core runs with pinned dependencies; time and maintenance cost remain. K2: clean startup and retained data verified, not every machine. K3.1–9: local HTTP, self-issued tokens, cross-port cookies, demo credentials, bounded stale claims and no copied-token revocation remain [local limitations](#known-limitations); policy, expiry and CSRF tests mitigate but do not eliminate these risks. K3.10–11: scoped reads and rejected server fields verified. K4/K4.1 and K5: serialization, rollback and conflict recovery verified; timeout, direct SQL and future writers remain risks. K6.1 weekday checks passed; K6/K7 holiday and allocation assumptions unverified and deferred. K9–11: automated samples and linked evidence reduce gaps but cannot replace candidate review.

**Candidate checklist (human review pending):** repeat both role journeys and cancellation with new dates; check alternate owner, expired session, stale review, every keyboard control, contrast and focus at desktop/tablet widths; compare saved API/SQL values before and after restart. Record observations and time log, confirm PR self-review, reconcile diagrams and final board evidence, then repeat the clean run on the final revision. Complete the mandatory review before starting optional features. No submission sign-off.

### Issue #7 database verification

Verified locally on PostgreSQL 18.7 using an isolated Compose project and alternate loopback ports. These checks cover the database part of [NFR-01](#nfr-01)–[NFR-03](#nfr-03), [D23](#d23), and [D37](#d37)–[D39](#d39). They do not verify leave workflows or sign-in.

| Check | Result |
|---|---|
| Locked backend restore/build and EF model drift | Build passed without warnings; `migrations has-pending-model-changes` found no drift. |
| Schema integrity | Applied and replayed the idempotent migration script with `psql`. A rolled-back SQL fixture verified the version default, valid half-day and rejected records, and rejection of invalid dates/duration, inconsistent decision fields, invalid versions, duplicate emails, unknown types and referenced-manager deletion. |
| Startup ([QA26](#qa26), persistence subset) | Both Compose images built and both fresh-volume runs seeded successfully, including the [clean checkout](#clean-checkout-verification). |
| Non-destructive rerun ([QA9](#qa9), [QA27](#qa27)) | Inserted one rejected fixture via SQL, changed an existing account name and type label, and ran `docker compose down` then `docker compose up -d --wait --wait-timeout 120` without deleting volumes. Compared all user, type, request and migration history rows before and after; they were unchanged, including decision metadata and password hashes. |

---

### Issue #8 authentication verification

Verified 2026-12-18 (Mauritius) at implementation commit `8a63f5c`. The planned UI and leave workflow verification is separate.

| Check | Result |
|---|---|
| Locked restore, Release suite and model drift ([QA33](#qa33), [QA41](#qa41)) | **42 passed, 0 failed, 0 skipped** using xUnit, WebApplicationFactory and PostgreSQL 18.7 Testcontainers. No EF model drift. |
| Auth and policy tests ([QA6](#qa6), [QA10](#qa10), [QA28](#qa28)) | All seeded roles, generic failures, legacy rehash, anonymous 401 and wrong-role 403 passed. Role tests use test-host-only routes; these do not pass [QA4](#qa4) or [QA11](#qa11) on real leave operations. |
| Security integration ([QA34](#qa34), [QA35](#qa35), [QA45](#qa45)) | Validated cookie-only transport, exact expiry, bad JWT rejection, secure production-mode cookie and HTTP refusal, disabled production demo seed, CSRF rejection without state changes, safe ProblemDetails and correlated log output without fixture secrets. HTTPS was simulated by the test host, not a deployed TLS connection. |
| Local Compose and direct API ([QA26](#qa26), [QA27](#qa27), [QA34](#qa34)) | Built API and frontend, started fresh PostgreSQL using alternate loopback ports with no database host binding, exercised login/me/logout for all three accounts and both preflight origins, inspected cookie flags and Docker logs, and confirmed account IDs and hashes persisted across a database/API stop and restart. Container SDK 10.0.405 and ASP.NET Core 10.0.16; patched the JWT dependency's [cryptography advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). |
| Clean clone ([QA26](#qa26)) | Copied the example configuration, generated fresh secrets, built and started the three services on separate alternate loopback ports with a new volume, and passed database health, manager login and logout. The existing default-port stack was left untouched. |
| Browser transport ([QA34](#qa34), [QA35](#qa35)) | Existing health button worked. From the running frontend origin, direct browser fetch logged in an employee, exposed safe fields but not Set-Cookie, retained identity after reload, rejected logout without the header without losing the session, then logged out with the header and returned 401. This was a browser transport check, not the future login or protected-route UI. |

After #8, the [employee](#issue-9-employee-request-verification) and [manager](#issue-10-manager-endpoint-verification) APIs were verified. Browser sessions are covered by [#12 evidence](#issue-12-frontend-authentication-verification) and employee views by [#13 evidence](#issue-13-employee-frontend-verification); see [#14 evidence](#issue-14-manager-frontend-verification) for the complete browser journeys. Deployed HTTPS remains untested.

### Issue #9 employee request verification

Verified **2026-12-18 (Mauritius)** on implementation commit `68ec996`. See [#9](https://github.com/aspyring/leave/issues/9), [API contract and manual steps](#employee-requests-api), and implementation commits `f30b20d` (calculation), `c6f1c2b` (reads), `bad5330` (submission), `e38526b` (locking tests) and `68ec996` (security tests).

| Verification | Observed result |
|---|---|
| Locked restore, Release build and full suite ([QA33](#qa33), [QA41](#qa41)) | Fresh pre-change baseline: **42 passed**. Final `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release`: **107 passed, 0 failed, 0 skipped**, using PostgreSQL 18.7 Testcontainers for API tests. Release build had zero warnings/errors. EF model-drift command reported no model changes. |
| Concurrent requests and rollback ([QA39](#qa39), [K4.1](#k4-1)) | Five focused runs of five tests passed. PostgreSQL wait chains showed queued writers; overlapping submissions across leave types had one success. Compatible requests succeeded; separate employees were not blocked by one another's row locks. Forced lock timeout and injected write failure returned 500, left no partial row and allowed a subsequent submission. |
| Manual isolated Compose API and database ([QA1](#qa1), [QA5](#qa5), [QA9](#qa9), [QA11](#qa11), [QA18](#qa18), [QA35](#qa35), [QA45](#qa45)) | Built the stack on loopback ports 13900/13901, using a separate PostgreSQL volume and no database host port. Health, login, annual/sick submission, own list/detail, role/ownership denial, validation, overlap, CORS, CSRF, logout, and trace-correlated logs matched expectations. Database snapshots showed only the two successful inserts for the completed run. Rows and owner detail were unchanged through down/up without volume removal and re-login. This verified direct API calls and the existing placeholder's availability, not leave UI or a new clean checkout. |

No runtime defect was observed in the final verification. The 409 overlap is distinct from timeout/other 500 failures. Frontend and manager workflows, cancellation, decision writes, balances, holidays, edits and half days were not exercised. Fixture outcomes verify reads and overlap predicates only.

### Issue #10 manager endpoint verification

**2026-12-18 (Mauritius)** — [#10](https://github.com/aspyring/leave/issues/10), [contracts and manual steps](#manager-requests-api). Base `10144d0` (merged #9); queue `e8bbe1d`, decisions `c47eba8`, concurrency `5e1b77b`, safe logging `a27f60c`, security tests `d821f6e`. No migration, seed or package changes.

| Check | Observed result |
|---|---|
| Automated regression (QA33) | Fresh baseline: 107 passed. At `d821f6e`, locked restores and API/test Release builds on SDK 10.0.404 succeeded with zero warnings/errors. `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release`: **140 passed, 0 failed, 0 skipped** (PostgreSQL 18.7 Testcontainers for integration). EF model check reported no changes. |
| Concurrency (QA8/17/24/29/39) | Five consecutive runs of all 16 employee and manager concurrency cases passed. Repeat the test command with `--filter "FullyQualifiedName~LeaveConcurrencyTests"`. [Manager tests](./backend.tests/ManagerLeaveConcurrencyTests.cs) observed PostgreSQL wait chains, two distinct manager sessions and independent scopes. Approve/approve, approve/reject and reject/reject each produced one 200 and one 409. A changed Pending version blocked both after waiting and during EF save. Same-employee submissions saw the preceding commit; another employee could proceed. |
| Failure and security (QA4/6/13/34/35/45) | Three-second lock timeout, forced update error and suppressed update returned 500, not 409. No partial decision; a fresh call succeeded after release. The [security tests](./backend.tests/ManagerLeaveSecurityTests.cs) checked roles, expired/invalid cookies, CSRF, CORS, overposting and safe logging. A synthetic provider exception exposed a reason in EF logs during development (B4); the strengthened test passed after the fix. |
| Direct API + PostgreSQL (QA2–6/8/9/12–14/35/45) | Built the API at `a27f60c` in isolated Compose project `leave-issue10-qa`, loopback 13910/13911, private database, separate volume. Direct Node HTTP calls and in-container psql checked Employee 1 annual leave (11–13 Jan 2027) and Employee 2 sick leave (14–15 Jan). Both appeared in the queue. Role, CSRF, invalid reason, overpost, absent ID and stale-version checks left both rows unchanged. Approval and rejection each stored version 2 with correct manager, timestamp and reason semantics. Queue emptied, repeats returned 409, and each owner retrieved only their own outcome. Logs included the conflict trace without test credentials, cookies or reasons. |
| Restart (QA9) | After `docker compose down` then `up -d` using the same overrides and volume, full decision rows matched the earlier snapshot and fresh employee sessions returned identical lists/details. The isolated stack was stopped without deleting its volume. |

These were backend and direct HTTP checks, not a new clean checkout or browser journey. For later UI confirmation, stale-review prompts and local timestamp checks, see [#14 evidence](#issue-14-manager-frontend-verification). See [#16](#issue-16-decision-metadata-verification) for the later outcome check. No cancellation, editing, balance or history endpoint was exercised.

### Issue #12 frontend authentication verification

2026-12-18 (Mauritius), base `fee997b`; API client `169845e`, Context `ba7984e`, routes/form `103465c`, retest `801997a`. Isolated Compose project `leave-issue12-qa`, production Next.js on localhost:13212, ASP.NET Core on localhost:18212, new private PostgreSQL 18.7 volume, synthetic users. Used the alternate-port setup described under [employee requests](#employee-requests-api) and separate Playwright Chromium 149 contexts. No committed browser suite ([D33](#d33)).

| Check | Observed |
|---|---|
| [FR-01](#fr-01), UC-01/02, F1/F7; QA6/10/46 | Both guest routes redirected to login. Wrong password returned generic 401 with persistent feedback and no session. Employee 1 and 2 each reached their own Employee home; Manager reached Manager home. Each refreshed with the correct identity, was redirected from the opposite route and login to their own home, signed out, then could not revisit it anonymously. No dashboard actions tested. |
| [NFR-01](#nfr-01), [NFR-04](#nfr-04), QA34/42 | Direct browser requests included credentials; no forwarding. Delayed bootstrap showed only session checking before identity. Login 200 followed by `/me` 200; logout 204 removed the cookie and `/me` returned 401. Observed localhost HttpOnly, Lax, /api, non-Secure local cookie and no-store. Invalid cookie on reload returned to login. Removed cookie plus accelerated browser poll, and logout with no cookie, explained lost sessions. Exact JWT expiry tested in the API suite, not by waiting an hour in Chromium. |
| QA35 | Trusted OPTIONS returned 204, exact origin, credentials and permitted header; another port received no CORS grant. Browser login/logout sent `X-CSRF-Protection: 1`. Direct login without header or with missing, null or mismatched origin returned 403. Browser logout missing/wrong header returned 403; identity remained valid. |
| [NFR-06](#nfr-06), QA30/44/47 | Empty fields and malformed email blocked POST, with inline errors and first-invalid focus. Tab/Enter covered inputs, show/hide, submit and sign-out; visible focus inspected. Login fit 1440, 768 and 360 px without horizontal overflow. Delayed login showed progress and repeated Enter produced one POST. Delayed logout disabled its button. Sign-in/out success messages appeared. |
| [NFR-12](#nfr-12), QA45 | Aborted requests distinguished connectivity from bad credentials. Bootstrap failure hid content and retry worked. Real CSRF denial, aborted logout, simulated 500 and simulated 204 without deletion did not report success; retry succeeded. Simulated blocked cookie prevented login confirmation. Local/session storage were empty in checked contexts; no demo password or JWT pattern found in monitored console, URLs or frontend/API container logs. |
| Regression (QA33/41) | [Test commands](#tests): locked test restore and Release suite **140 passed, 0 failed, 0 skipped**. Node 24.13.0: lint with zero warnings, strict typecheck and Next.js 16.5.3 production build passed. Both Compose images built. |

[D11](#d11)–[D16](#d16), D24–25, D28–31 and [D46](#d46)–[D49](#d49) remain unchanged. Context keeps only safe identity and UI state. A visible signed-in tab rechecks every minute and when it becomes visible; displayed identity can lag expiry or another tab’s logout until revalidation. A cold 401 cannot distinguish a new visitor from expiry. Kestrel’s HTTP Date and cookie Expires differed by 3,600 or 3,601 seconds in browser samples; the API boundary test checks the shared cookie/JWT expiry against issuance, not HTTP Date. No deployed TLS, full accessibility audit, clean-clone retest or leave UI verification in this increment.


---

### Issue #13 employee frontend verification

2026-12-18, base `c488240`; client `ddfc7c3`, dashboard/detail `a38c60f`, form `06d61e3`, retests `27d320f`. Isolated Compose project `leave-issue13-qa`, localhost 13213/18213, separate PostgreSQL volume, synthetic accounts. Playwright automation against production Next.js in headless Chrome (America/Los_Angeles). No human manual run, manager UI end-to-end pass, or full WCAG claim.

| Coverage | Observed |
|---|---|
| [FR-02](#fr-02), UC-03/F2, R3 (type), R8; QA1/35/47 | Empty list, Annual 8–11 Jan 2027 and Sick 12 Jan saved as Pending. List refreshed with two and one working days respectively. Checked exact POST keys and CSRF header. Delayed request disabled submit; repeated Enter made no extra POST. |
| [FR-03](#fr-03), FR-05 display, UC-04/F4, R14–15, D39; QA2/3/5/11/14 | Employee 2 began empty and saved an overlapping date independently. Manager redirected from employee URL; manager API approved #1 and rejected #2. After logout and fresh login the owner saw only their two records, with matching detail status, reason, manager ID 3 and decision time (10:45 UTC → 14:45 Mauritius). Cancelled text checked separately with an intercepted response, not a cancellation. [List](docs/evidence/employee-requests.png) · [Decision](docs/evidence/employee-decision.png) |
| [FR-07](#fr-07), NFR-07, R5/6/16/17/20, D19–20/23/41/43; QA7/16–18/36/37/40 | Missing, backwards, past and cross-year input never posted. Weekend-only 400 showed the API field message; Pending and Approved overlaps showed 409 guidance. At browser clock 4 Jan 2027 20:30 UTC, 4 Jan blocked and 5 Jan reached intercepted POST. Server clock not frozen in browser run. Leave dates unchanged. |
| NFR-01/04/06/12, D12–16/25/28–31/46–49; QA30/34/44–47 | Loading, first invalid focus, Tab/Enter, visible outline and no horizontal overflow at sampled 360/768/1280 widths. Aborted GET recovered on refresh. Aborted POST and simulated 500 kept a warning and blocked resubmit. Discarded a real 201: list showed the saved request without replay. Removing the cookie led to real GET and POST 401 with login explanation; exact expiry covered by API tests. |
| Diagnostics and regression; QA33/41/45 | Empty local/session storage; no demo password or JWT patterns detected in monitored console or checked container logs. No unexpected console failures after icon fix; expected failed HTTP requests during negative tests. [Test commands](#tests): lint (zero warnings), strict typecheck, production and Compose builds passed. No frontend test script; temporary browser harness. Release backend suite: 140 passed, none failed or skipped. |

### Issue #14 manager frontend verification

**18 Dec 2026, Mauritius.** Base `61ba231`; contracts `e08b0a1`, queue/detail `4fb5e28`, both dialogs and recovery `0b2b980`, accessibility fix and retest `0b5a689`. Temporary Playwright harness, headless Chrome (America/Los_Angeles), production Next.js, isolated Compose project `leave-issue14-qa`, loopback 13214/18214 and private PostgreSQL volume. Synthetic users only; a second manager (ID 4) was added only to this test database. **Automated browser and database observations, not candidate manual QA.** [Manual steps](#try-both-browser-workflows).

| Coverage | Observed result |
|---|---|
| FR-01–04, UC-01–04/08, F1–4, R1/8/12/15; QA1/4/12/46 | Both roles landed on their own dashboard even via the other URL. Employee redirect made no manager API read. [Queue](docs/evidence/manager-queue.png) showed both employees and IDs in API order, with type, ISO dates, saved duration and Pending text. Users signed out between roles. |
| Approval: FR-04/05, UC-09, R14/20, D23/39; QA2/14 | Employee 1 submitted Annual #4, 8–10 Mar 2027 (3 working days), saw Pending and signed out. Manager opened fresh detail, dismissed then [confirmed approval](docs/evidence/manager-approval.png). Success toast and new queue without #4. Owner signed back in and saw [Approved](docs/evidence/approved-outcome.png). PostgreSQL: manager 3, 11:11:46 UTC, null reason, version 2. |
| Rejection: FR-04/05, UC-10, R2/14; QA3/13/14 | Employee 2 submitted Sick #5, 18–19 Mar (2 working days), saw Pending and signed out. Empty and whitespace-only attempts focused the error field without POST. Manager [confirmed rejection](docs/evidence/manager-rejection.png). Toast, refreshed queue without #5 and [owner result after fresh login](docs/evidence/rejected-outcome.png) matched PostgreSQL: manager 3, 11:11:58 UTC, version 2, “Team coverage is needed on these dates.” trimmed. Both decision times equalled updated times and displayed as 15:11 Mauritius. |
| K5, NFR-05, F3/F7, R18–19, D21–22; QA8/24/29 | Changed #2’s dates, days and version 1 → 2 by isolated SQL while approval was open. POST still sent 1: real 409, row stayed Pending, warning and refreshed dates; no replay. After fresh review, Manager 4 rejected before Manager 3 confirmed. Second 409 left only the winner at version 3. An old list led to detail 404 with no actions. Separately released competing browser POSTs together on #7: rejection 200, approval 409, both queues empty; only manager 4, reason and one increment persisted. No edit UI or balance tested. |
| K3/K5, NFR-04/06/12, D14/29/31/46–49; QA30/34/35/45/47 | Observed direct requests, HttpOnly cookie, CSRF header and exact decision keys. Aborted list/detail GETs recovered via Refresh. Intercepted reason 400 kept input, 403 showed access denial. Aborted rejection plus failed queue refresh blocked actions until a successful read; draft restored on reopening the same version. Simulated 500 was uncertain, not a conflict. Discarded a real 200 for #6: no success claim or retry; queue empty, DB Approved once. Cookie removal caused real GET and decision 401 with sign-in explanation. Exact expiry covered by the API suite. |
| NFR-06, D13/28/30/31; QA30/44/47 | Loading, empty, keyboard retry for both roles, Tab/Shift+Tab containment, visible focus, named alert dialogs, initial Cancel or reason focus, Escape/Cancel without writes, trigger focus restoration and invalid field association checked. Delayed confirmations disabled actions; repeated Enter sent one POST per decision. No horizontal overflow at sampled 360/768/1280 widths. See B8; not full WCAG or cancellation coverage. |
| Persistence and diagnostics; QA9/33/41/45 | After Compose restart without volume deletion, four public user records and six full request rows matched the pre-restart snapshot. Fresh owner sessions still showed #4 and #5. No unexpected application console errors, credential/token or test reason matches in monitored console and checked Compose logs; empty local/session storage at login. Next.js DevTools reported no config, session or compilation issues with rejection open in development. |
| [Regression commands](#tests) | ESLint with zero warnings, strict typecheck, host and Compose production builds passed. No frontend test script. Locked test restore and Release backend regression: **140 passed, 0 failed, 0 skipped**. Candidate manual checks, final regression and clean-checkout review remain separate. |

### Issue #15 cancellation verification

2026-12-18 · [#15](https://github.com/aspyring/leave/issues/15) depends on [#9](https://github.com/aspyring/leave/issues/9) and [#13](https://github.com/aspyring/leave/issues/13). Verified against main `ba89f97` plus this branch. Disposable PostgreSQL test databases and a separate Compose project `leave-issue15-qa` (localhost 13215/18215, private DB volume, synthetic users). No development DB reset.

| Coverage | Observed result |
|---|---|
| FR-06, UC-05/F5, NFR-04, D42/47/48, R13/15, QA5/15/35 | [Seven API cases](./backend.tests/EmployeeCancellationTests.cs) covered owner success, fresh session reads, foreign/missing 404, anonymous 401, role/CSRF 403, invalid fields 400 and stale/terminal 409. Direct HTTP as Employee 2: foreign #1 → 404; #6 stale → 409, matching → 200, repeat → 409. Responses were no-store. |
| NFR-05, D21–23/33, R5/18/19, QA17/39/45 | [Ten coordinated and failure cases](./backend.tests/CancellationConcurrencyTests.cs). Independent clients queued behind a PostgreSQL blocker, verified via blocking PIDs. Two cancels or cancel vs approve/reject produced one 200 and one 409. Both manager orders tested. Overlap first → 409; cancellation first → replacement 201. Timeout, suppressed write and injected failure returned 500, left the row unchanged and allowed a subsequent cancellation. |
| FR-03/04/06, NFR-06, D28/31, QA15/30/47 | Playwright Chromium: submitted #7, saw Pending, opened named alert dialog with focus on Keep request, cycled Tab, dismissed by Escape and Keep with zero POSTs. Delayed confirmation showed loading and disabled controls; repeated Enter sent one POST. Toast and Cancelled detail, reload, manager empty queue, then Employee 1 replacement #8 on 2027-03-09. Dialog fit 360 px width. |
| K5, QA8/15/47 | Manager with #2 open got stale approval feedback after cancellation. API also blocked rejection. Manager wins on #3/#4 refreshed employee detail to Approved/Rejected with explanation and no cancel control. Simulated stale Pending detail on #9 sent version 2 against stored 1: real 409, no replay. Simulated 500 refreshed Pending. Removing the cookie before confirmation returned to login with an explanation. |
| K4.1, QA45/47 | Aborted POST and recovery GET left a persistent error and no action until successful refresh. Dropping a committed response reloaded Cancelled without a false success toast (B9). No unexpected console or page errors; guest/expired 401s, intended 409/500 and aborted requests were visible. |
| Persistence, D23/39 | Direct psql comparison across normal DB, API and frontend container restarts matched the selected fields on all eight rows then present (IDs, owners, start dates, statuses, versions, timestamps and decision fields). Six Cancelled rows at version 2, later UTC updates and null decision metadata. Fresh owner GET #6 matched the original 200. |
| [Regression commands](#tests) | Release suite **140 baseline → 157 passed, 0 failed, 0 skipped**. ESLint (zero warnings), strict typecheck and host/Compose production builds passed. Browser checks were automated, not candidate manual sign-off or a full accessibility audit. FR-08/R7, QA19/20/38 and balance restoration are not verified. |

---

### Issue #16 decision metadata verification

2026-12-18 — [#16](https://github.com/aspyring/leave/issues/16) depends on #10 and #13. Earlier #10 and #14 evidence covered storage and employee retrieval. The manager saw only a status notification. At `df18436` the manager also sees the validated POST response using the employee detail component. This is a confirmation, not FR-10 history. A lost response cannot be reconstructed from the pending queue.

| Check | Fresh evidence on isolated synthetic data |
| --- | --- |
| QA2/3/14, FR-04/05, R2/14, D23/39 | Playwright: Employee 1 submitted two Annual requests. Manager approved #1 and rejected #2. Each left the queue; each confirmation and the owner's detail after signing back in showed manager ID 3 and 18 Dec 2026, 17:38 Mauritius. Only #2 showed the trimmed reason. The employee list showed both statuses. |
| QA9/14, K6.1 | Compose project `leave-issue16-qa` (13216/18216): psql snapshots matched across down/up without volume removal (three IDs/roles, both request IDs, owners, statuses, versions and decision fields). Manager 3, version 2, decision = update at 13:38:01.867456 and 13:38:07.058192 UTC respectively; approval reason NULL. Owner GETs returned matching Z timestamps; Employee 2 received 404 for both IDs. QA40 remains partial: no combined frozen-clock midnight journey. |
| QA33, K3/K4/K5 | Release suite on main `765134d` and after UI change: **157 passed, 0 failed, 0 skipped** each. Existing PostgreSQL tests cover blank reasons, forbidden/server-controlled fields, failed writes, terminal retries, stale versions, competing managers and cancellation races (QA8/13/15/24/29). Pending and Cancelled have no decision fields. No duplicate tests added. Backend log search found no synthetic reason. Frontend strict lint, production build, typecheck and Compose build passed. |

**Risk review:** K3 (NFR-04): cookie policy, CSRF and owner checks unchanged; display ID, not manager account details. K4/K5 (NFR-05, D21/22/39, R13/14/19): lock employee, reread Pending and reviewed version, save status, actor, UTC instant, reason and version together; a loser cannot replace the winner. K6.1: one Mauritius formatter for both roles. K10/K11: distinguish saved confirmation from history and retain candidate review. No new persistence defect or design change.

### Issue #18 working-day consistency

2026-12-18 - [#18](https://github.com/aspyring/leave/issues/18) depends on closed #9. For UC-03, FR-02/07, NFR-07 and R5/6/16/17/20, the form estimates inclusive Monday through Friday dates on change and validates again on submit. Only type and dates are sent. D19/20 reject zero weekdays and cross-year requests. D23: compare against Mauritius today; step ISO dates in UTC, never local time. D43: the API calculator remains authoritative. Confirmation and saved views use returned daysTaken, never historical recalculation.

| Check | Local result at c450bff |
|---|---|
| Regression | Base 7b01470: 157 backend tests passed. Final: 159 passed, none failed or skipped (15 calculator tests including new Friday-Sunday and leap cases). Run `dotnet test backend.tests --no-restore -c Release`; append `--filter FullyQualifiedName~LeaveCalculatorTests` for the subset. |
| Frontend | From frontend: `node --test working-days.test.mjs` 17/17, including missing/impossible, past, reversed, year boundary, upper sentinel and Mauritius midnight. `npm run lint -- --max-warnings 0`, `npm run typecheck` and `npm run build` succeeded. |
| QA18, K6.1 | Isolated Compose leave-issue18-qa (13218/18218, fresh PostgreSQL). Playwright: Employee 1 Annual Fri 4 to Mon 7 June 2027, neither weekday a holiday. Estimate 2; Enter sent only leaveTypeCode/startDate/endDate. HTTP 201 #1 daysTaken 2; confirmation, My requests, detail and manager queue all 2; psql days_taken 2.0 Pending. Employee 2 direct Sick POST 11-14 June: #2 API 2, SQL 2.0, queue 2. |
| Validation and K9 | February 2027 live changes: 1-1, 1-5, 5-7 and 6-8 showed 1, 5, 1 and 1. Reversed, cross-year and cleared end replaced the estimate. Enter on 6-7 showed weekday guidance and focused End date. Direct POST 12-13 June returned 400; sole request #1 and full-row checksum unchanged. 28 Feb to 1 Mar 2028 showed 3 in a 320px frame (305px client/scroll width). |

K6.1: matching cases mitigate drift; device clock and timezone data can still differ from the server. K9 checks are samples, not an accessibility audit. K10/K11: evidence scoped to these builds; candidate review pending. Initial browser session check failed during API startup; Retry reached login. No calculation discrepancy or product defect found. K6 unchanged: no holiday deduction, coverage-year gate or half days; no holiday or half-day QA sign-off. No balance changes or changes to D1-D49.

## 10. Defects, fixes and retests

No new mandatory product defect reproduced in the [74b97ea regression](#mandatory-mvp-regression). B1–B9 below are historical fixes and retests. Missing self-review evidence and incomplete handover records are disclosed in sections 8 and 11, not counted as product fixes.

| ID | Found in (QA ID) | Description | Fix (commit / PR) | Retest result | Status |
|---|---|---|---|---|---|
| B1 | [QA10](#qa10) | During development, MVC rejected validation attributes on the initial positional login DTO. | Use an explicit request class with property validation (`08fb2ca`). | Login, invalid input and generic failures passed. | Fixed before commit |
| B2 | [QA45](#qa45) | Wrong-role response in the test host lacked a ProblemDetails body. | Register the API problem writer before MVC; write auth rejections explicitly and mark the probe as an API controller (`025e105`). | Wrong-role 403 has a sanitized body and correlation ID. | Fixed and retested |
| B3 | [QA33](#qa33) | During #9 development, a qualified type reference in the new submission test resolved to the wrong namespace and failed compilation. | Import the authentication namespace and use the DTO name (`bad5330`). | Focused read/submission tests and the full Release suite passed. | Fixed before commit |
| B4 | [QA45](#qa45) | A test trigger echoed a synthetic rejection reason in an exception. EF update diagnostics logged it despite a safe HTTP 500. | Filter the EF Update category; keep the central handler’s exception type and trace ID (`a27f60c`). | Failure injection retested: no reason in application logs or response; trace matched, row unchanged, subsequent decision succeeded. | Fixed and retested |
| B5 | [QA30](#qa30) | Disabling the password input during login dropped keyboard focus on connectivity failure. | Keep fields read-only while pending and disable submission (`801997a`). | After an aborted POST, password retained focus; Enter retried once despite repeated Enter during the delay. | Fixed and retested |
| B6 | QA40 | Implicit Intl clock ignored Playwright’s fixed date; an intended negative test saved a synthetic request against the real date. | Pass an explicit Date to formatToParts (`27d320f`). | Previous Mauritius day blocked, current day reached interception. Testability issue, not evidence of a live date shift. | Retested |
| B7 | QA44/47 | Failed submission could leave focus on the document after disabling submit. Chrome also requested a missing favicon. | Focus persistent alert and provide app icon (`27d320f`). | Alert focused, Tab reached My requests, Enter returned to list. No favicon 404. | Retested |
| B8 | QA44 | Reject trigger text contrast measured 4.01:1 normally and 3.31:1 on hover; the 1 px label gap let the textarea focus outline touch the text. | Use darker rose text and a block label (`0b5a689`). | Chrome computed colours composited in canvas: 8.00:1 normally, 6.68:1 on hover. Gap 8 px; keyboard focus and both journeys retested. | Fixed and retested |
| B9 | QA47 | After a lost response, recovery said an already cancelled request could not be cancelled. | Report the saved Cancelled status and that no further action is needed (`14b476e`). | Dropped #8 response after commit; fresh GET showed the corrected message. | Fixed and retested |

---


## 11. Status and limitations

Each area is labelled working, verified, incomplete or untested. The written plan is complete. Infrastructure verification is recorded in the [setup guide](#infrastructure-verification); see the [mandatory regression](#mandatory-mvp-regression) for the latest results. Candidate QA and final handover remain open.

| Area | Status | Notes |
|---|---|---|
| Authentication | Verified locally | [API](#issue-8-authentication-verification) and [#12 evidence](#issue-12-frontend-authentication-verification): sign-in, restoration, role navigation, failure recovery and sign-out. |
| Request and decision workflow | Verified locally by automation | Both browser journeys, competing managers, ambiguous writes and retained records after restart. See [#14 evidence](#issue-14-manager-frontend-verification). |
| Access rules | Backend verified | Role and ownership checks, pending-only manager review and manager eligibility rechecks. See [#10 evidence](#issue-10-manager-endpoint-verification). |
| Frontend screens | Core workflow verified locally | [Employee](#issue-13-employee-frontend-verification) and [manager](#issue-14-manager-frontend-verification) views. [Cancellation](#issue-15-cancellation-verification) verified. [Decision metadata](#issue-16-decision-metadata-verification) verified. [Working-day consistency](#issue-18-working-day-consistency) verified. Balances (#17) outstanding. |
| Docker Compose startup | Verified locally | Clean clone verified on default loopback ports; see [setup evidence](#clean-checkout-verification). |
| Migrations and sample data | Verified locally | Core PostgreSQL schema, startup migration, and repeatable demo account and leave-type seeding. See [issue #7 database verification](#issue-7-database-verification). |

### Known limitations

- Employee create/list/detail/cancel and manager queue/detail/approve/reject are implemented. Balance restoration is deferred to #17. See [scope boundaries](#scope-boundaries-and-open-decisions).
- Overlap protection depends on every application writer acquiring the same employee lock before reading or changing leave state. Direct SQL writes can bypass business rules. Sustained lock contention can exceed the existing three-second command timeout ([K4.1](#k4-1)); clients should check the saved list before resubmitting after an uncertain failure.
- The self-issued JWT is an assessment choice ([K3.1](#k3-1)); Microsoft [recommends standards-based OAuth/OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) for production. The local HTTP exception and shared demo password are not for production; login throttling and stronger account protections are deferred ([K3.2](#k3-2), [K3.9](#k3-9)).
- Logout deletes the cookie but cannot revoke a copied token until expiry ([D16](#d16), [K3.6](#k3-6)). Bootstrap, employee creation and manager reads/decisions reject observed role drift. The manager check does not lock the manager row or serialize out-of-band role changes with commit. Employee reads still trust a validated role claim until expiry ([K3.7](#k3-7)). Cookies are not port-isolated ([K3.8](#k3-8)).
- The planned scope excludes statutory eligibility, accrual and carry-over; cross-year requests are rejected. No full legal or WCAG compliance is claimed.
- General manager decision history is Should-have; employee-specific history and email notifications are deferred ideas. See [future ideas](#future-ideas).
- Manager recovery is not history: an empty queue does not identify the winning decision. Rejection drafts are in memory only, not durable across reload, session loss or a change of version. Public holidays, editing and half days are not implemented.

### Submission readiness

Apply the following checklist before submission ([D35](#d35)). Unchecked items are not claims of completed work. If a mandatory item cannot be completed, disclose it in this section rather than recording a false pass.

- [x] Employee submission and the saved outcome after a later sign-in work end to end.
- [x] Manager approval and rejection both work, with the required decision metadata and rejection reason.
- [x] Authentication, role and ownership restrictions are verified directly against the API.
- [x] Data survives normal container restarts; Docker setup is verified from a clean clone.
- [ ] Mandatory manual QA and final regression have been executed and documented across UI, API and database. The [candidate persistence and multi-tab checks](#candidate-performed-manual-qa) passed; they do not complete this gate.
- [x] Defects, fixes, retests, deferred features and remaining limitations are documented.
- [ ] All four design diagrams reflect the delivered implementation; review the actual schema and API.
- [ ] Task tracker history, initial and progress evidence and incremental commits are accessible.
- [ ] At least one meaningful pull request has validation evidence, is self-reviewed and merged.
- [ ] Actual effort and AI contributions/checks are recorded separately from estimates.
- [ ] README links, setup instructions and evidence are checked; placeholders and guidance comments are resolved or explicitly disclosed.
- [ ] No real credentials, secrets or personal data are committed; the public GitHub repository is ready for submission through the provided channel.

---

## 12. Effort and AI record

### Planning budget

The flexible 24-hour budget ([D36](#d36)) is a planning estimate, not a record of time worked or an assessment-imposed hours limit. The submission window is seven calendar days from receipt. Reallocate effort as needed; prioritise Must-have scope and mandatory QA over optional features.

| Phase | Planned hours |
|---|---:|
| Planning and requirements | 3 |
| Design diagrams | 2 |
| Repository, Docker and database setup | 2 |
| Backend implementation | 6 |
| Frontend implementation | 5 |
| QA, fixes and retests | 4 |
| Documentation and submission | 2 |
| **Total** | **24** |

### Actual effort

Record approximate actual hours from the clock-in/clock-out log, including learning time. Do not copy the budget into the actual-effort table.

| Phase | Approx. hours |
|---|---|
| Planning and journey map | TODO |
| Design diagrams | TODO |
| Repo, Docker and database setup | TODO |
| Backend (auth, rules, endpoints) | TODO |
| Frontend | TODO |
| QA and fixes | TODO |
| README and handover | TODO |
| **Total** | TODO |

### AI tools used

| Tool | What it contributed | How I checked it |
|---|---|---|
| ChatGPT | Requirements consolidation, planning alternatives, decision log and documentation updates. | Candidate confirmed D12–D36; internal Markdown links and table structure checked during consolidation. Candidate review of the final files and all application verification remain pending. |
| Codex + Microsoft Learn MCP | Drafted and implemented #8 with candidate-approved refinements; verified ASP.NET Core 10 cookie, JWT, CORS, authorization and test-host APIs against official docs. | Reviewed diffs, ran locked builds, real PostgreSQL tests, Compose/API checks and direct browser verification. Candidate review and full leave workflow QA remain pending. |
| Codex + Microsoft Learn MCP (#9) | Planned and implemented the employee API, PostgreSQL integration tests and QA documentation. Context7 was unavailable; official PostgreSQL/Npgsql documentation supplied provider guidance. | Reviewed the scoped diff, ran baseline and final tests, verified isolated Compose behavior and persistence, and recorded the [observed evidence](#issue-9-employee-request-verification). Candidate review remains pending; no new clock-in/out total supplied. |
| Codex + Microsoft Learn MCP (#10) | Implemented the approved manager API plan, integration tests, logging fix and documentation. Consulted official EF Core and PostgreSQL guidance; Context7 unavailable. | Locked builds, coordinated PostgreSQL tests and isolated Compose checks in [#10 evidence](#issue-10-manager-endpoint-verification). Candidate review pending. No time-log estimate inferred. |
| Codex + Context7 and shadcn MCP (#12) | Implemented direct browser authentication, Context, login and role homes. Consulted current framework docs and installed Next.js guides. | Reviewed diffs, ran frontend checks, API regression and isolated browser checks; see [#12 evidence](#issue-12-frontend-authentication-verification). Candidate review pending. |
| Codex + Context7 MCP (#13) | Implemented employee UI, API integration, browser probes, fixes and documentation. Consulted React and Next.js docs. | [#13 evidence](#issue-13-employee-frontend-verification); candidate review pending. Human effort not measured; no estimate counted as actual time. |
| Codex + Context7 MCP (#14) | Implemented the manager client, shared details, queue, shadcn confirmations and recovery. Used GitHub CLI for scope and Next.js DevTools for diagnostics. | [Automated browser, database and regression evidence](#issue-14-manager-frontend-verification). Candidate review and manual QA pending. No clock-in/out data supplied; no human effort inferred. |
| Codex + Context7 MCP (#15) | Read the issue with GitHub CLI, checked EF Core, React and Base UI docs, implemented cancellation, tests and documentation. | Diff review, [Release regression, Playwright, direct HTTP and PostgreSQL checks](#issue-15-cancellation-verification). No human clock-in/out data supplied; candidate review pending. |
| Codex (#16) | Inspected GitHub scope, design and existing tests; added manager confirmation details and updated documentation. | [Regression, Playwright, API and SQL evidence](#issue-16-decision-metadata-verification). Context7 unavailable; reused existing interfaces. Human time not supplied; candidate review pending. |
| Codex (mandatory regression) | Audited main, GitHub issues and project, ran clean Compose, automated tests, browser, direct HTTP and SQL checks; updated this report. | [Agent evidence and limits](#mandatory-mvp-regression); candidate review and actual time pending. |
| Codex (#18) | Implemented date assessment, tests, preview and saved confirmation; ran isolated browser, API and SQL checks. | [Evidence](#issue-18-working-day-consistency). Context7 unavailable. Human effort not supplied; candidate review pending. |

---


## 13. System design

**System design complete — all four design deliverables reviewed and confirmed; not implementation evidence.** The four design deliverables, in order, are the use case, ER, class and data flow diagrams. The standalone state diagram was removed at the candidate's request [#4](https://github.com/aspyring/leave/issues/4#event-39762720395); the [business rules](#34-proposed-rules), lifecycle constraints and their QA checks remain unchanged. The candidate has confirmed the ER, class and data flow design choices in [D37](#d37)–[D49](#d49).

### 13.1 Use case diagram

The diagram describes externally visible user goals and the system boundary, not the order of screens or internal processing. Three actors appear outside the boundary: Guest (unauthenticated user), authenticated Employee and authenticated Manager. Guest represents an authentication state, not a stored user role. Solid lines denote associations, not workflow transitions. Unmarked use cases are Must-have; dashed outlines and explicit priority labels identify optional capabilities. The model uses Mermaid as a GitHub-friendly approximation of a UML use case diagram.

```mermaid
flowchart LR
    G[Guest - unauthenticated]
    E[Employee]
    M[Manager]
    subgraph LMS[Leave Management System]
        direction TB
        subgraph AUTH[Authentication]
            direction TB
            UC01([UC-01 Sign in])
            UC02([UC-02 Sign out])
        end
        subgraph EMP[Employee capabilities]
            direction TB
            UC03([UC-03 Submit leave request])
            UC04([UC-04 View own requests and outcomes])
            UC05([UC-05 Cancel own pending request])
            UC06([UC-06 View own yearly balances - Should])
            UC07([UC-07 Edit own pending request - Could])
        end
        subgraph MGR[Manager capabilities]
            direction TB
            UC08([UC-08 Review shared pending queue])
            UC09([UC-09 Approve pending request])
            UC10([UC-10 Reject pending request])
            UC11([UC-11 View general decision history - Should])
        end
    end
    G --- UC01
    E --- UC02 & UC03 & UC04 & UC05 & UC06 & UC07
    M --- UC02 & UC08 & UC09 & UC10 & UC11
    classDef optional stroke-dasharray: 5 4;
    class UC06,UC07,UC11 optional;
```

#### Use case traceability

| ID | Actor | Goal and successful outcome | Priority | Requirements | Representative QA |
|---|---|---|---|---|---|
| UC-01 | Guest (unauthenticated user) | Sign in with valid credentials and access the appropriate role-specific dashboard. | Must | [FR-01](#fr-01), [NFR-04](#nfr-04) | [QA6](#qa6), [QA10](#qa10), [QA34](#qa34) |
| UC-02 | Employee and Manager | Sign out, clear the browser session and return to sign-in. | Must | [NFR-04](#nfr-04), [D16](#d16) | [QA34](#qa34) |
| UC-03 | Employee | Submit a valid leave request; the API saves it as Pending and returns the calculated duration. | Must | [FR-02](#fr-02), [FR-07](#fr-07) | [QA1](#qa1), [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37) |
| UC-04 | Employee | View only their own requests, saved outcomes and rejection reasons, including after a later sign-in. | Must | [FR-03](#fr-03), [FR-05](#fr-05) | [QA2](#qa2), [QA3](#qa3), [QA5](#qa5), [QA14](#qa14) |
| UC-05 | Employee | Confirm cancellation of their own pending request; retain the cancelled record and restore reserved days if balances are delivered. | Must | [FR-06](#fr-06), [FR-08](#fr-08) (conditional) | [QA15](#qa15), [QA19](#qa19) (conditional) |
| UC-06 | Employee | View their remaining annual and sick leave balances for the selected supported calendar year. | Should | [FR-08](#fr-08) | [QA19](#qa19), [QA38](#qa38) |
| UC-07 | Employee | Edit their own pending request; revalidate and persist changes, adjusting any existing reservation. | Could | [FR-11](#fr-11), [FR-07](#fr-07) | [QA23](#qa23), [QA24](#qa24) |
| UC-08 | Manager | View pending requests from any employee and inspect a request's details before deciding. | Must | [FR-04](#fr-04), [NFR-04](#nfr-04) | [QA4](#qa4), [QA12](#qa12) |
| UC-09 | Manager | Confirm approval of a reviewed pending request; persist the Approved outcome, deciding manager and timestamp. | Must | [FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05) | [QA2](#qa2), [QA8](#qa8), [QA14](#qa14), [QA29](#qa29) |
| UC-10 | Manager | Enter a non-blank rejection reason and confirm rejection; persist the Rejected outcome, reason, deciding manager and timestamp. | Must | [FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05) | [QA3](#qa3), [QA13](#qa13), [QA14](#qa14), [QA29](#qa29) |
| UC-11 | Manager | View the shared history of approved and rejected requests. | Should | [FR-10](#fr-10) | [QA12](#qa12) |

#### Preconditions and cross-cutting behaviour

- UC-01 (sign in) is accessible without an authenticated session. Guests can open the login page and submit credentials; valid credentials establish a session and determine the dashboard from the stored Employee or Manager role. Invalid credentials leave the user unauthenticated. No Guest role is stored in the database. UC-02 (sign out) is available to authenticated employees and managers; signing out or session expiry returns the browser to the unauthenticated state. See [FR-01](#fr-01), [QA6](#qa6), [QA10](#qa10) and [QA34](#qa34).
- All protected use cases require a valid authenticated session; the API enforces role and ownership independently of the UI ([NFR-04](#nfr-04)). Guests cannot access protected pages or API resources. A valid session is a precondition, not an action repeated inside every use case. Managers cannot submit leave or edit/cancel an employee's request; employees cannot review the manager queue, decide requests or view another employee's records.
- Submission and editing apply the date, overlap and working-day rules in [FR-07](#fr-07). If delivered, [FR-09](#fr-09) (public holiday exclusion; Should) is part of the automatic day calculation, and [FR-12](#fr-12) (half days; Could) is a request-form option, not an independent user goal. Editing remains conditional on FR-11. Balance validation, reservation and restoration are internal behaviour of the relevant use cases when FR-08 is delivered.
- Approval and rejection are distinct user goals. Rejection reason and decision metadata are mandatory parts of the corresponding successful decision, not standalone use cases. Decisions, cancellation and edits are permitted only while Pending; request versions, transactions and employee-level locks protect state and integrity ([NFR-05](#nfr-05)). A stale decision requires a fresh review. Terminal outcomes remain final.
- The UI provides confirmation dialogs for terminal actions, inline validation, loading/empty states and persistent errors as specified in [NFR-06](#nfr-06). A failed action does not imply a saved change.
- Email notifications (IDEA-01) and employee-specific manager leave history (IDEA-02) remain [future ideas](#future-ideas) and are deliberately excluded from the diagram. No administrator, payroll system or external holiday API is assumed.

Keep this model consistent with the [requirements](#39-requirements), [journey](#6-the-journey) and [QA record](#9-qa-record). The use case model was reviewed before ER design; see the QA record for executed checks. Update the model if optional scope is deferred or the shipped implementation differs.

### 13.2 Entity relationship diagram

**Relational model — candidate-approved design choices.** This is a target schema, not an existing EF Core migration. The model covers the agreed scope, including the optional balance and holiday features, without requiring those features for the core workflow. See the [use cases](#131-use-case-diagram), [business rules](#34-proposed-rules) and [requirements](#39-requirements).

```mermaid
erDiagram
    USERS ||..o{ LEAVE_REQUESTS : submits
    USERS |o..o{ LEAVE_REQUESTS : decides
    LEAVE_TYPES ||..o{ LEAVE_REQUESTS : classifies
    USERS ||--o{ LEAVE_BALANCES : owns
    LEAVE_TYPES ||--o{ LEAVE_BALANCES : classifies
    USERS {
        bigint id PK
        varchar email UK
        varchar display_name
        text password_hash
        varchar role
    }
    LEAVE_TYPES {
        varchar code PK
        varchar display_name
    }
    LEAVE_REQUESTS {
        bigint id PK
        bigint employee_id FK
        varchar leave_type_code FK
        date start_date
        date end_date
        varchar day_part
        decimal days_taken
        varchar status
        bigint decided_by_id FK "nullable"
        timestamptz decided_at "nullable"
        text rejection_reason "nullable"
        timestamptz created_at
        timestamptz updated_at
        int version
    }
    LEAVE_BALANCES {
        bigint employee_id PK, FK
        varchar leave_type_code PK, FK
        int calendar_year PK
        decimal allocated_days
        decimal remaining_days
    }
    PUBLIC_HOLIDAYS {
        date holiday_date PK
        varchar name
    }
```

The diagram shows physical foreign keys only. The holiday calendar is consulted by date range, so it has no foreign key to a request. A request's corresponding balance is found by employee, leave type and the year of its start date; there is deliberately no direct balance foreign key in this draft, because FR-08 is optional. When balances are delivered, the service must require an existing matching allocation before accepting a request and protect it within the same transaction. Solid identifying relationships form part of the balance's composite primary key; dashed relationships are non-identifying. The two relationships between users and requests have distinct meanings.

#### Entity responsibilities and keys

| Entity | Responsibility and proposed keys | Scope | Requirements |
|---|---|---|---|
| `users` | One account per person; generated bigint primary key; canonical email uniquely identifies sign-in; display name, password hash and one role (`Employee` or `Manager`). Guest is not persisted. | Must | [FR-01](#fr-01), [NFR-04](#nfr-04) |
| `leave_types` | Seeded reference data: stable codes `Annual` and `Sick`, with readable names. No administrative leave-type management. | Must | [FR-02](#fr-02), [FR-08](#fr-08) (conditional balance) |
| `leave_requests` | One row per request, including owner, type, date range, calculated duration, status, final decision metadata, timestamps and version. Retain terminal rows. | Must; half-day behaviour is Could | [FR-02](#fr-02), [FR-03](#fr-03), [FR-04](#fr-04), [FR-05](#fr-05), [FR-06](#fr-06), [FR-07](#fr-07), [FR-10](#fr-10), [FR-11](#fr-11), [FR-12](#fr-12), [NFR-05](#nfr-05) |
| `leave_balances` | Composite primary key `(employee_id, leave_type_code, calendar_year)`; initial allocation and available balance stored as exact decimals. | Should (FR-08) | [FR-08](#fr-08), [D20](#d20) |
| `public_holidays` | One row per official holiday date, with its name; dates for 2026 and 2027, subject to source verification. | Should (FR-09) | [FR-09](#fr-09), [D18](#d18) |

All fields shown are required except the three decision-related fields explicitly marked nullable. `decimal` denotes PostgreSQL `numeric(5,1)` / C# `decimal`, not floating-point arithmetic. `date` maps to C# `DateOnly`; `timestamptz` stores UTC instants. Generated bigint IDs, email sign-in, the separate leave-type lookup, final decision fields on the request, and stored allocation/remaining values are confirmed design choices (see [D37](#d37)–[D40](#d40)). The composite balance key is the proposed mapping consistent with the approved yearly balance model; exact EF Core mapping remains to be verified. Normalise email consistently before storage and lookup (for the proposed synthetic accounts, trim and use invariant lowercase); never expose password hashes through API DTOs. No plaintext credentials, JWTs or Guest records are stored.

#### Relationships and cardinalities

| Relationship | Cardinality and meaning |
|---|---|
| User submits request | Each request has exactly one employee owner; an employee can have zero or many requests. |
| User decides request | Each request has zero or one deciding manager; a manager can decide zero or many requests. Pending and Cancelled rows have no deciding manager. |
| Leave type classifies request | Each request has exactly one type; a type can classify zero or many requests. |
| User owns balance | Each balance has exactly one employee owner; an employee can have zero or many balance rows across types and years. |
| Leave type classifies balance | Each balance has exactly one type; a type can classify zero or many balance rows. |

The two user-role restrictions require backend enforcement because a normal foreign key to `users.id` alone cannot distinguish an employee from a manager. There is no manager-to-employee assignment: managers share the queue. Restrict deletion of referenced users and types; no user, type or request deletion workflow is in scope.

#### Integrity constraints and indexes

| Area | Proposed enforcement | Representative QA |
|---|---|---|
| Accounts and references | Primary keys, unique canonical email, required fields, role check; foreign keys from requests and balances to users/types, with restrictive deletion; API enforces roles and ownership. | [QA4](#qa4), [QA5](#qa5), [QA10](#qa10), [QA11](#qa11), [QA27](#qa27), [QA28](#qa28) |
| Request dates and duration | Database checks: end date is not before start date, dates share a year, duration is positive and in 0.5-day increments; `day_part` in `FullDay`, `Morning`, `Afternoon`. A half day has identical dates and duration 0.5; full-day duration is a whole number. API computes working days, rejects past start and zero working days, and validates holiday coverage if enabled. Without half days, only FullDay is accepted. | [QA7](#qa7), [QA16](#qa16), [QA18](#qa18), [QA21](#qa21), [QA22](#qa22), [QA25](#qa25), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| Decision consistency | Status check permits `Pending`, `Approved`, `Rejected`, `Cancelled`. Approved/Rejected require both decision fields; Pending/Cancelled require both to be null. Only Rejected has a non-blank rejection reason; other statuses have null reason. API enforces allowed transitions, manager role and immutable terminal outcomes. | [QA2](#qa2), [QA3](#qa3), [QA8](#qa8), [QA13](#qa13), [QA14](#qa14), [QA15](#qa15), [QA29](#qa29) |
| Balance integrity (conditional) | Composite primary key prevents duplicate employee/type/year allocations. Check allocated and remaining values are non-negative half-day increments and remaining does not exceed allocated. Supported years are 2026/2027; seed only employees. API coordinates reservation and restoration. | [QA19](#qa19), [QA20](#qa20), [QA27](#qa27), [QA38](#qa38) |
| Concurrency and active overlaps | Version starts at 1 and remains positive; increment after successful mutations. Service obtains the employee row lock before querying authoritative state, checking overlaps and modifying records in one transaction. Stale manager versions return 409. | [QA17](#qa17), [QA20](#qa20), [QA24](#qa24), [QA25](#qa25), [QA29](#qa29), [QA39](#qa39) |
| Read paths | Propose indexes on requests `(employee_id, status, start_date, end_date)` for overlap queries, `(employee_id, created_at)` for own history, `(status, created_at)` for manager queue and `(status, decided_at)` for decided history if delivered. Index deciding-manager FK if useful. Primary/unique keys already index balances, holiday dates, type codes and email. Review query plans before adding further indexes. | [QA12](#qa12), [QA43](#qa43) (conditional performance) |

Enforce the database checks through migrations and test the constraints against actual PostgreSQL; use the existing linked QA scenarios and the planned integration suite, not an in-memory substitute. The API remains responsible for cross-row and time-dependent rules. Static checks cannot alone prove a valid state transition, an overlap-free request, or correct available balance.

#### Balance and decision persistence

- With FR-08 enabled, reserve the calculated duration at creation, leave the reservation unchanged on approval, and restore it exactly once on rejection or cancellation. A pending edit releases the previous reservation and applies the new reservation (including a different type or year) atomically, after validation; a failed edit rolls back everything. The original request is excluded from its own overlap check. No reservation ledger is needed for the agreed scope. The invariant is `remaining_days = allocated_days - sum(days_taken of matching Pending or Approved requests)` when all allocations start unused. Seed missing allocations only; never overwrite existing balances on restart.
- Confirmed overlap interpretation ([D41](#d41)): compare inclusive calendar ranges for the same employee, across all types, in Pending or Approved status; two single-day half requests on the same date conflict only when their half-day periods match, and a full day conflicts with either half. Under this interpretation even intersecting ranges that share only a non-working day conflict; working-day exclusions affect the duration, not the date-range conflict rule. A working-time-only overlap policy was considered but not selected.
- Store the final manager, timestamp and rejection reason (if applicable) directly on the request. There is at most one decision; general decision history reads Approved/Rejected rows. Keep Cancelled rows for the employee's own history. `updated_at` records the latest mutation, not a separate cancellation audit trail. No separate decisions, audit events, session, role or team tables are necessary for the current fixed-role, JWT-based scope. Full edit history and per-employee manager history are not being introduced.
- When optional functionality is deferred, omit its table/behaviour where appropriate and reconcile migrations, documentation and the QA record. Keep core requests independent of optional balances and holidays. Use `FullDay` for all requests if half days are deferred.

**Approval and implementation boundary:** the candidate confirmed generated bigint IDs, email login, a separate leave-type reference table, decision metadata on the request, stored allocated and remaining days, and inclusive calendar-range overlap checks. Exact SQL, EF Core mapping and migration tests follow during implementation. No migrations or PostgreSQL checks have been executed in this documentation round.

### 13.3 Class diagram

**Logical class model — candidate-approved boundaries ([D42](#d42)–[D45](#d45)).** This is a design view of the ASP.NET Core backend, not an inventory of implemented classes. It follows [D26](#d26), the approved [ER model](#132-entity-relationship-diagram), and the [use case traceability](#use-case-traceability). Controller/service boundaries are confirmed; exact class and operation names, signatures and endpoints remain implementation details. No additional tables or functional requirements are introduced.

#### Backend class relationships

```mermaid
classDiagram
    direction TB
    class AuthController {
        +SignIn()
        +GetCurrentUser()
        +SignOut()
    }
    class EmployeeLeaveController {
        +CreateRequest()
        +ListOwnRequests()
        +GetOwnRequest()
        +CancelRequest()
        +EditRequest()
        +GetOwnBalances()
    }
    class ManagerLeaveController {
        +ListPending()
        +GetRequest()
        +Approve()
        +Reject()
        +ListDecided()
    }
    class AuthService {
        +Authenticate()
        +GetCurrentUser()
    }
    class JwtTokenService {
        +IssueToken()
    }
    class PasswordHasher~User~ {
        +VerifyHashedPassword()
    }
    class LeaveRequestService {
        +CreateAsync()
        +ListOwnAsync()
        +GetOwnAsync()
        +CancelAsync()
        +EditAsync()
        +ListPendingAsync()
        +GetForManagerAsync()
        +DecideAsync()
        +ListDecidedAsync()
    }
    class LeaveCalculator {
        +CalculateDays()
        +Overlaps()
    }
    class LeaveBalanceService {
        +GetOwnBalancesAsync()
        +Reserve()
        +Restore()
        +AdjustReservation()
    }
    class TimeProvider {
        +GetUtcNow()
    }
    class AppDbContext {
        +Users
        +LeaveTypes
        +LeaveRequests
        +LeaveBalances
        +PublicHolidays
    }
    AuthController ..> AuthService
    AuthService ..> JwtTokenService
    AuthService ..> PasswordHasher
    AuthService ..> AppDbContext
    JwtTokenService ..> TimeProvider
    EmployeeLeaveController ..> LeaveRequestService
    EmployeeLeaveController ..> LeaveBalanceService
    ManagerLeaveController ..> LeaveRequestService
    LeaveRequestService ..> LeaveCalculator
    LeaveRequestService ..> LeaveBalanceService
    LeaveRequestService ..> TimeProvider
    LeaveRequestService ..> AppDbContext
    LeaveBalanceService ..> AppDbContext
```

`LeaveBalanceService` and its controller operation are conditional on FR-08. `EditRequest`/`EditAsync` are conditional on FR-11; `ListDecided`/`ListDecidedAsync` on FR-10. Holiday exclusion and half-day handling are conditional on FR-09 and FR-12 respectively. Dependencies are shown with dashed arrows; they are not ownership or inheritance relationships. `PasswordHasher<User>` and `TimeProvider` are framework types, not custom implementations. The authentication controller's sign-out operation represents the session boundary; ASP.NET Core clears the matching cookie directly as confirmed in [D47](#d47). No JWT revocation or server-side session table is implied.

#### Domain entity classes

```mermaid
classDiagram
    direction TB
    class User {
        +long Id
        +string Email
        +string DisplayName
        +string PasswordHash
        +UserRole Role
    }
    class LeaveType {
        +string Code
        +string DisplayName
    }
    class LeaveRequest {
        +long Id
        +long EmployeeId
        +string LeaveTypeCode
        +DateOnly StartDate
        +DateOnly EndDate
        +DayPart DayPart
        +decimal DaysTaken
        +LeaveStatus Status
        +Nullable~long~ DecidedById
        +Nullable~DateTime~ DecidedAt
        +string RejectionReason
        +DateTime CreatedAt
        +DateTime UpdatedAt
        +int Version
    }
    class LeaveBalance {
        +long EmployeeId
        +string LeaveTypeCode
        +int CalendarYear
        +decimal AllocatedDays
        +decimal RemainingDays
    }
    class PublicHoliday {
        +DateOnly HolidayDate
        +string Name
    }
    User "1" -- "0..*" LeaveRequest : employee owner
    User "0..1" -- "0..*" LeaveRequest : deciding manager
    LeaveType "1" -- "0..*" LeaveRequest : classifies
    User "1" -- "0..*" LeaveBalance : owns
    LeaveType "1" -- "0..*" LeaveBalance : classifies
```

This entity view maps one-to-one to the ER model; the two User associations have different meanings and require backend role checks. `RejectionReason` is nullable except on rejection. `DateTime` timestamps are UTC; `DateOnly` avoids leave-date timezone shifts. `UserRole`, `DayPart` and `LeaveStatus` are proposed C# enums mapped to the approved database string values (not additional tables). Leave type remains a separate reference entity, not an enum-only schema. Optional `LeaveBalance` and `PublicHoliday` entities are included only if their respective features are delivered; the holiday calendar has no direct foreign key to requests.

#### Class responsibilities and verification

| Class or component | Responsibility | Representative QA |
|---|---|---|
| `AuthController`, `AuthService`, `JwtTokenService` | Public sign-in, credential verification using ASP.NET Core PasswordHasher, JWT issuance with one-hour lifetime, current-user identity; protected sign-out at the session boundary. See the confirmed cookie transport and CSRF design in [13.4](#134-data-flow-diagram). | [QA6](#qa6), [QA10](#qa10), [QA34](#qa34), [QA35](#qa35) |
| `EmployeeLeaveController` | Employee-only HTTP actions; obtain identity from authenticated claims, map input/output DTOs and return appropriate status codes. Never trust an employee ID supplied by a client as proof of ownership. | [QA1](#qa1), [QA5](#qa5), [QA11](#qa11), [QA15](#qa15), [QA23](#qa23) |
| `ManagerLeaveController` | Manager-only queue, detail and decision actions; optional decided history. Forward reviewed version and reason to the service. | [QA2](#qa2), [QA3](#qa3), [QA4](#qa4), [QA12](#qa12), [QA13](#qa13), [QA29](#qa29) |
| `LeaveRequestService` | Shared business rules, role/ownership scoping, terminal state checks, request creation/edit/cancel/decision and reads; own transaction and employee-level row lock for every mutation. | [QA8](#qa8), [QA14](#qa14), [QA17](#qa17), [QA24](#qa24), [QA39](#qa39), [QA42](#qa42) |
| `LeaveCalculator` | Pure calculation of working-day duration and inclusive date/half-day overlap; accepts holiday dates loaded by the service when FR-09 is delivered. No database or HTTP dependency. | [QA16](#qa16), [QA18](#qa18), [QA21](#qa21), [QA25](#qa25), [QA36](#qa36), [QA37](#qa37) |
| `LeaveBalanceService` (conditional) | Read yearly allocations; reserve, restore or adjust tracked balance rows within the request service's existing transaction. No independent commit. | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) |
| `AppDbContext` | EF Core entity mappings, queries, persistence and database constraints. Optional DbSets only for delivered features. | [QA9](#qa9), [QA27](#qa27), [QA42](#qa42) |
| `TimeProvider` and business-date conversion | Inject time for deterministic testing; compute the Mauritius business date and UTC timestamps. | [QA16](#qa16), [QA40](#qa40) |
| ASP.NET Core authorization, JWT middleware, exception handling and `ILogger` | Cross-cutting role policies, token validation, ProblemDetails, safe correlation and structured logging. No separate class or library required merely to wrap built-in functionality. | [QA4](#qa4), [QA6](#qa6), [QA35](#qa35), [QA45](#qa45) |

#### Proposed DTO boundaries

DTOs are separate from EF entities. The following are illustrative contracts, not final API signatures. Never serialise `User.PasswordHash`, navigation graphs or internal token material in ordinary responses.

| DTO | Proposed fields and purpose |
|---|---|
| `SignInRequest` | Email and password; validate on server, never log credentials. |
| `CurrentUserResponse` | Id, display name, email, role; no password hash or JWT. JWT issuance remains inside ASP.NET Core; the JWT is sent only in the HttpOnly cookie, not in the JSON DTO. |
| `CreateLeaveRequest` / `EditLeaveRequest` | Leave type code, start date, end date, day part (if delivered). Owner, calculated duration, state and timestamps are server-controlled. |
| `ApproveLeaveRequest` / `RejectLeaveRequest` | Reviewed version; rejection additionally requires non-blank reason. Manager identity and decision timestamp are server-controlled. |
| `CancelLeaveRequest` | Reviewed version only. Employee identity, status and UTC timestamp are server-controlled. |
| `LeaveRequestResponse` | Request id, type, dates, day part, duration, status, timestamps, final decision metadata and version. Manager-facing response may include employee identity; employee responses are restricted to owned requests. |
| `LeaveBalanceResponse` (conditional) | Leave type, calendar year, allocated days and remaining days for the authenticated employee. |

#### Transaction and dependency boundaries

- Controllers handle HTTP and authorization policies; services enforce ownership, business rules and atomic transitions. Keep `AppDbContext` scoped per request and use the same instance/transaction across request and balance changes. Do not create a generic repository layer just to wrap EF Core.
- For any leave mutation, identify the target employee from authenticated identity or an authorized request lookup, acquire that employee's row lock inside the transaction, then re-read authoritative request/balance state before checking transitions, versions, overlap and availability. Never rely on a pre-lock snapshot. A failed mutation rolls back all changes. Increment version on each successful mutation; manager decisions require the reviewed version and stale decisions return 409.
- Calendar overlap uses the approved inclusive-range interpretation ([D41](#d41)), not the set of counted working days. Only active Pending/Approved requests block overlap; opposite single-day halves remain compatible when delivered. Day-count calculation is independent of overlap detection.
- Confirmed service separation ([D42](#d42)–[D45](#d45)): keep a single request service for both roles and a small pure calculator; use a separate balance helper only when balances are delivered. The balance helper never owns a second transaction.
- Authenticated identity comes from validated JWT claims; Next.js remains a presentation-only frontend; the browser calls ASP.NET Core directly. See the approved cookie and CSRF flow in [13.4](#134-data-flow-diagram). Authentication middleware, exception handling and logging remain cross-cutting rather than business entities.

**Implementation boundary:** the controller split, shared request service, pure calculator, conditional balance helper and direct EF Core access are confirmed. The authentication classes and DTOs are delivered as described in the [API setup](#authentication-api) and [issue #8 verification](#issue-8-authentication-verification). The shared service now handles [employee create/list/detail/cancel](#employee-requests-api) and [manager pending review and decisions](#manager-requests-api). Editing, balances and decided history remain design-only.

### 13.4 Data flow diagram

**Approved logical data flow — candidate confirmed D46–D49.** The diagrams describe movement of data, not a state diagram or an API route inventory. They follow the [use case model](#131-use-case-diagram), [ER model](#132-entity-relationship-diagram) and approved [class model](#133-class-diagram). Existing requirements and feature priorities remain unchanged. The transport/security choices below refine [D11](#d11), [D15](#d15)–[D17](#d17) and are confirmed in [D46](#d46)–[D49](#d49).

#### Context diagram (level 0)

```mermaid
flowchart LR
    G[Guest]
    E[Employee]
    M[Manager]
    P([0. Leave Management System])
    G -->|Credentials| P
    P -->|Sign-in result and session| G
    E -->|Own request inputs and queries| P
    P -->|Own requests, outcomes and optional balances| E
    M -->|Queue queries and reviewed decisions| P
    P -->|Request details and decision results| M
    E -->|Sign-out request| P
    M -->|Sign-out request| P
    P -->|Session cleared| E
    P -->|Session cleared| M
```

PostgreSQL and Next.js are inside the system boundary at this level. Guest is an unauthenticated actor, not a stored role.

#### Level 1 — logical data flows

```mermaid
flowchart TB
    G[Guest]
    E[Employee]
    M[Manager]
    subgraph S[Leave Management System]
        P1([1.0 Browser UI and direct API client])
        P2([2.0 Authentication and identity])
        P3([3.0 Leave queries and mutations])
        D1[(D1 Users)]
        D2[(D2 Leave requests)]
        D3[(D3 Leave types)]
        D4[(D4 Yearly balances - optional)]
        D5[(D5 Public holidays - optional)]
        P1 -->|Credentials or HttpOnly cookie; required CSRF header for unsafe methods| P2
        P2 -->|Safe identity result; Set-Cookie or deletion| P1
        P2 -->|Account lookup| D1
        D1 -->|Account and password hash| P2
        P1 -->|HttpOnly cookie and request DTO or query; CSRF header for mutations| P3
        P3 -->|Safe response DTO or ProblemDetails| P1
        P3 -->|Employee lock and account lookup| D1
        D1 -->|Account identity and role| P3
        P3 -->|Queries and atomic changes| D2
        D2 -->|Request records and versions| P3
        P3 -->|Type lookup| D3
        D3 -->|Type codes and names| P3
        P3 -->|Balance queries and atomic changes| D4
        D4 -->|Yearly allocations and remaining days| P3
        P3 -->|Holiday date query| D5
        D5 -->|Holiday dates| P3
    end
    G -->|Credentials| P1
    P1 -->|Login result and cookie| G
    E -->|Own queries, submission, edit or cancellation| P1
    P1 -->|Own data and action results| E
    E -->|Sign-out request| P1
    P1 -->|Session cleared| E
    M -->|Queue queries and decisions with version| P1
    P1 -->|Queue, details and action results| M
    M -->|Sign-out request| P1
    P1 -->|Session cleared| M
```

All stores are logical tables within one PostgreSQL database, not separate services. P3 includes the ASP.NET Core authorization middleware, controllers, shared request service, pure calculator and conditional balance helper. Optional stores and flows apply only if the corresponding features are delivered. The login and logout transport is detailed below; no password hash, JWT response body or internal database record is returned to browser JavaScript.

#### Trust boundaries and authentication transport

```mermaid
flowchart LR
    B[Browser - React UI]
    N[Next.js frontend - loopback port]
    A[ASP.NET Core API - loopback port]
    DB[(PostgreSQL - internal network)]
    B -->|Page and asset requests| N
    N -->|UI and client JavaScript| B
    B -->|Direct credentialed API requests; cookie and CSRF header| A
    A -->|Safe JSON or ProblemDetails; Set-Cookie or deletion| B
    A -->|EF Core queries and transactions| DB
    DB -->|Stored rows| A
    T[Reviewer API client] -.->|Direct API tests; cookie jar and required Origin/header| A
```

Confirmed design ([D46](#d46)–[D49](#d49)):

- **Transport:** Next.js serves the UI and client JavaScript. Browser-side `fetch` calls the configured ASP.NET Core API base URL with `credentials: "include"`; no Next.js API forwarding, BFF, reverse proxy or frontend database access. ASP.NET Core permits credentialed CORS only for the exact configured frontend origin (scheme, hostname and port); allow the required methods and headers, handle OPTIONS preflight without requiring authentication or the CSRF header, and never combine credentials with a wildcard origin. The API validates authentication, roles and ownership on protected calls. CORS is not authorization.
- **Cookie:** ASP.NET Core issues and validates the JWT, sets a host-only cookie (omit Domain) with HttpOnly, SameSite=Lax, Path=/api and expiry no later than the JWT's one-hour expiry. Use Secure over HTTPS and an explicit local HTTP exception only for the assessment environment. Use the same hostname and scheme for frontend and API; different ports are different origins but do not make them cross-site. Cookies are not isolated by port, so do not treat a port or cookie path as a security boundary. No JWT in React state, browser storage, JSON response bodies, URLs or logs. Do not cache authenticated responses (`Cache-Control: no-store`). Logout is a CSRF-protected API POST that clears the cookie with the matching name and path; previously copied JWTs remain valid until expiry. No refresh tokens or session table.
- **CSRF:** ASP.NET Core requires the exact configured trusted `Origin` and a custom header (`X-CSRF-Protection: 1`) for every unsafe browser request, including login and logout. Reject missing, null or mismatched origins or headers with 403, before any mutation. GET/HEAD do not mutate business data; OPTIONS handles preflight only. SameSite and CORS complement but do not replace the server-side CSRF check. No authentication bypass for direct API tools: for manual QA, use a cookie jar and send the configured Origin and required custom header on unsafe requests, including login. Tests can inject invalid or expired cookie JWTs in controlled fixtures without exposing tokens through browser-facing endpoints. No additional bearer-header login endpoint is required.
- **Local networking:** publish both frontend and API on loopback only, for normal browser use and independent API testing. Proposed Compose mappings are `127.0.0.1:3000:3000` and `127.0.0.1:8080:8080`; use `localhost` consistently in the browser. PostgreSQL is reachable only through the Compose network; use `docker compose exec` for inspection. Exact ports, service names and environment variable names are implementation details. Local HTTP is not production security; production requires HTTPS and a reviewed deployment configuration.
- **Session bootstrap:** React Context stores safe current-user data and loading/authentication state only, fetched directly from the API on initial load and refresh with credentials included. Do not render protected data until identity is confirmed. A 401 clears UI authentication state and returns the user to login; a 403 shows a forbidden message without treating the user as unauthenticated. ASP.NET Core may clear the matching expired/invalid cookie. The API remains the security boundary.

Implementation reference: [OWASP CSRF prevention guidance](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html). Local authentication transport is implemented; see [#12 evidence](#issue-12-frontend-authentication-verification) for coverage and limitations.

#### Main data flows and verification

| Flow | Data and processing | Result / failure behaviour | Traceability |
|---|---|---|---|
| F1 — Sign in and restore session | Guest sends credentials directly to the API with the required Origin/header; AuthService verifies the password hash; ASP.NET Core issues the JWT in its HttpOnly cookie. On reload a credentialed current-user call returns safe identity. | Valid login redirects by role; invalid login leaves no authenticated session. Expiry requires sign-in again. | [FR-01](#fr-01), [NFR-04](#nfr-04), [QA10](#qa10), [QA34](#qa34), [QA35](#qa35) |
| F2 — Employee submission | DTO carries leave type, dates and optional day part. API derives employee identity; request service locks employee row, validates authoritative data, calculates duration and reserves optional balance within one transaction. | Commit Pending request and return saved DTO; reject invalid input or conflicts without partial writes. | [FR-02](#fr-02), [FR-07](#fr-07), [FR-08](#fr-08), [QA1](#qa1), [QA17](#qa17), [QA20](#qa20), [QA39](#qa39) |
| F3 — Manager review and decision | Manager retrieves pending details and version; submits approve or reject with reviewed version and required rejection reason. Service locks employee, re-reads state and version, records deciding manager and UTC timestamp; restores optional balance on rejection only. | Commit final decision or return 409 for stale/terminal requests; no duplicate decision or balance update. | [FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05), [QA2](#qa2), [QA3](#qa3), [QA13](#qa13), [QA14](#qa14), [QA29](#qa29) |
| F4 — Employee returns later | Authenticate if needed; API queries only own requests and returns saved outcomes and optional balances. | UI displays persisted data; no access to other employees' records. | [FR-03](#fr-03), [QA5](#qa5), [QA9](#qa9), [QA2](#qa2), [QA3](#qa3) |
| F5 — Cancel or edit | Owner submits cancellation or optional edit; service locks employee, checks Pending and validates edit; restores or adjusts optional balance atomically. | Return updated DTO/version, or reject without mutation. | [FR-06](#fr-06), [FR-11](#fr-11), [QA15](#qa15), [QA23](#qa23), [QA24](#qa24) |
| F6 — Optional read flows | Employee reads yearly allocations; manager reads general decided history; backend applies role/ownership restrictions. | Safe DTOs and loading/empty/error states. No employee-specific manager history feature. | [FR-08](#fr-08), [FR-10](#fr-10), [QA19](#qa19), [QA12](#qa12), [QA38](#qa38), [QA46](#qa46) |
| F7 — Sign out and error recovery | Direct API sign-out POST with CSRF checks clears the cookie; mutation errors flow through ProblemDetails or equivalent safe transport error. UI clears or refreshes relevant state; conflict requires renewed review, not automatic mutation retry. | No JWT or secrets in responses/logs; appropriate 401/403/409 and safe server errors. | [FR-01](#fr-01), [NFR-12](#nfr-12), [QA34](#qa34), [QA35](#qa35), [QA45](#qa45), [QA47](#qa47) |

#### DFD implementation and verification gate

The candidate approved [D46](#d46)–[D49](#d49). [Issue #8 verification](#issue-8-authentication-verification) records the checks for authentication, CORS, CSRF, browser transport, and loopback exposure. [Issue #9 verification](#issue-9-employee-request-verification) and [#10 evidence](#issue-10-manager-endpoint-verification) cover employee and manager APIs. Browser authentication is covered by [#12 evidence](#issue-12-frontend-authentication-verification). Direct leave UI transport and recovery samples: [#13](#issue-13-employee-frontend-verification) and [#14 evidence](#issue-14-manager-frontend-verification). See remaining cross-cutting checks under [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) and [QA45](#qa45).

### 13.5 Design deliverables

| Diagram | Purpose | Status |
|---|---|---|
| Use case | Actors and user goals. | Reviewed in [13.1](#131-use-case-diagram) |
| ER | Database entities, relationships, keys and integrity constraints. | Approved in [13.2](#132-entity-relationship-diagram) |
| Class | Backend class responsibilities and relationships. | Approved boundaries in [13.3](#133-class-diagram) |
| Data flow | Movement of data between users, frontend, backend API and PostgreSQL. | Approved in [13.4](#134-data-flow-diagram) |
