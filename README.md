# Leave Management

I built this leave management application for the Grubbs Co. Product Full Stack Engineer assessment. An employee can request time off, a manager can approve or reject it, and the employee can sign back in later to see the decision.

| Project | Details |
|---|---|
| Repository | [aspyring/leave](https://github.com/aspyring/leave) |
| Task board (GitHub Project) | [Leave Management System](https://github.com/users/aspyring/projects/2) (access may be restricted) |
| Initial plan snapshot | [Planning board](./docs/evidence/github-projects-board.jpg) - capture date unconfirmed |
| Pull request | [#28](https://github.com/aspyring/leave/pull/28) - see [evidence](#pull-request) |
| Submitted | Not submitted |
| Delivery status | The mandatory minimum viable product (MVP), [yearly leave balances](#leave-balance-verification), [public holiday exclusion](#public-holiday-verification), [half days](#half-day-verification), [local decision emails](#decision-email-verification), [manager history](#manager-history-verification) and the [frontend redesign](#frontend-accessibility-verification) are implemented. Automation verified the local services, authentication and both decision journeys. I confirmed [D1](#d1)–[D63](#d63) and [recorded my manual checks](#candidate-performed-manual-qa). See the [final regression](#qa20-final). [Final review and quality assurance (QA) remain open](#submission-readiness). |

## Contents

1. [Product summary](#1-product-summary)
   - [How the application works](#how-the-application-works)
   - [Technical glossary](#technical-glossary)
2. [Setup guide](#2-setup-guide)
   - [Test accounts](#seeded-test-users) · [Authentication API](#authentication-api) · [Tests](#tests)
   - [Try both browser workflows](#try-both-browser-workflows) · [Existing database upgrade](#upgrading-an-existing-database)
   - [Mauritius public holidays](#mauritius-public-holidays) · [Employee requests API](#employee-requests-api)
   - [Decision emails in Mailpit](#decision-emails-in-mailpit)
   - [Manager requests API](#manager-requests-api)
3. [Plan](#3-plan)
   - [Questions](#32-open-questions-and-my-answers) · [Assumptions](#33-assumptions) · [Rules](#34-proposed-rules) · [Risks](#36-risks)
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
9. [QA record](#9-qa-record) · [Final regression](#qa20-final) · [Measured performance](#q20-performance)
   - [Candidate checks](#candidate-performed-manual-qa) · [Agent regression](#mandatory-mvp-regression) · [Balance verification](#leave-balance-verification) · [Holiday verification](#public-holiday-verification) · [Earlier verification](#issue-7-database-verification)
   - [Decision email verification](#decision-email-verification)
   - [Manager history verification](#manager-history-verification)
   - [Frontend accessibility verification](#frontend-accessibility-verification)
   - [Colour and calendar follow-up](#colour-and-calendar-follow-up)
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

I wanted an employee to be able to answer two questions without having to ask a manager: “Has my request been decided?” and, if it was rejected, “Why?” That meant saving the decision with the request so the answer would still be there after the employee signed out.

I kept the approval process simple. Managers share one queue, so there is no need to maintain reporting lines. Payroll integration, statutory eligibility and leave accrual are outside the scope of this exercise. The [original plan](#3-plan) also covers optional features. The [delivered rules](#7-rules-and-assumptions) and [limitations](#known-limitations) describe what works today.

### How the application works

- **Who can act?** The browser displays the user interface (UI). The backend application programming interface (API) checks who signed in and what they may do. An employee can see only their own requests. Any manager can review the shared pending queue, but cannot submit leave as an employee.
- **How many days?** Friday to Monday covers four calendar dates. Normally this costs two days, but if Friday is a public holiday it costs only one. The form previews the charge; the API calculates and saves it independently. An active request still blocks an overlap even if the only shared date is a Sunday or public holiday.
- **Can I take half a day?** Choose Morning or Afternoon on one working date. Each uses 0.5 days. A booked morning leaves the afternoon available, but blocks a full day. See the [calendar examples](#half-day-verification).
- **How much is available?** For each of 2026 and 2027, employees start with 22 Annual and 15 Sick days under the [assessment assumptions](#a1). Submission reserves days. Approval keeps that reservation; rejection or cancellation releases it once. See the [balance rules](#r7).
- **Which date applies?** A leave date has no time of day. The API compares it with today in Mauritius, not the device's local date. Decision times represent instants: PostgreSQL stores them in Coordinated Universal Time (UTC) and the UI displays Mauritius time (UTC+4).
- **How will I know?** The employee dashboard shows the saved outcome. For the assessment, [Mailpit](#decision-emails-in-mailpit) captures a copy of the decision email locally instead of delivering it to an external inbox.
- **What if two people act at once?** The API locks the employee's database row so that only one operation at a time can change that employee's leave. The next operation waits, then reads the committed data again. A transaction saves related changes together or rolls them all back. A version number separately protects the manager: if the request changed since review, the API refuses the decision rather than applying it to unseen details.
- **What survives a restart?** PostgreSQL keeps its files in a named Docker volume, separate from the container. Recreating containers with the same volume preserves the records. Removing the volume deletes them. See the [restart evidence](#candidate-manual-qa--data-persistence).

### Technical glossary

| Term | Meaning in this application |
|---|---|
| JSON Web Token (JWT) | A signed record of the account ID, role and expiry. The API verifies the signature before trusting these statements (claims). The subject identifies the account. |
| HttpOnly cookie | The browser sends this cookie with eligible requests, but page scripts cannot read its value. A cookie jar is the equivalent store used by a direct API client. |
| Cross-origin resource sharing (CORS) | The frontend and API use different ports. The API tells the browser which origin (scheme, host and port) may read responses with credentials. A preflight is an initial `OPTIONS` request to check permission. |
| Cross-site request forgery (CSRF) | A different site could try to make the browser act with an existing cookie. The API checks the origin and a custom header before accepting changes. CORS alone is not an access check. |
| Entity Framework Core (EF Core) | The backend maps C# objects to database rows using this library. Migrations apply schema changes. Seeding adds missing initial records without replacing existing ones. |
| Data transfer object (DTO) | A contract specifying which fields a client can send or receive. It is not the full database record. |
| Mutation and terminal state | A mutation changes stored data. Approved, Rejected and Cancelled are final (terminal) states: no further decision or cancellation is allowed. |
| HTTP responses | 200 indicates success, 201 creation and 204 success without a body. 400 indicates invalid input, 401 missing or invalid authentication, 403 refusal, 404 a resource not found or not disclosed, 405 an unsupported method and 409 a conflict. 500 indicates a server error and 503 an unavailable service. |
| ProblemDetails and trace ID | A structured error response describes the failure. Its identifier lets a reviewer find the corresponding log entry without logging private leave details. |
| SQL and psql | Structured Query Language (SQL) is used to inspect stored records. `psql` is the PostgreSQL command-line client. A checksum summarises row contents for comparison before and after a restart. |
| Test fixture and regression | A fixture provides controlled test data or conditions. Regression checks repeat earlier tests to see whether a change has broken existing behaviour. |
| Database (DB) keys | A primary key identifies one row. A foreign key (FK) refers to a row in another table. A composite key uses several fields together. |
| Testing tools | xUnit runs backend tests. WebApplicationFactory runs the API in a test host. Testcontainers supplies temporary PostgreSQL databases. Playwright drives a browser; axe checks selected accessibility rules. |
| Build and review terms | A software development kit (SDK) supplies build tools. Long-term support (LTS) identifies a support track. A pull request (PR) records a proposed change and its review. |
| WCAG and p95 | The Web Content Accessibility Guidelines (WCAG) inform selected checks, not a compliance claim. A 500 ms 95th percentile (p95) target means at least 95% of measured calls should finish within 500 ms. |
| Owner | The user account an entity belongs to. |

---

## 2. Setup guide

This setup starts the frontend, API and PostgreSQL ([#6](https://github.com/aspyring/leave/issues/6)) plus [local email capture](#decision-emails-in-mailpit), initialises the core leave database ([#7](https://github.com/aspyring/leave/issues/7)), and serves the [authentication](#authentication-api), [employee](#employee-requests-api) and [manager](#manager-requests-api) APIs. [Frontend authentication](https://github.com/aspyring/leave/issues/12) lets each user sign in to the appropriate dashboard. Employees can submit and inspect requests in the browser. Managers can [review and decide requests in the browser](#try-both-browser-workflows).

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

On macOS/Linux use `openssl rand -base64 32`. Copy the output into the ignored file; do not share it. For a host-run API set `Authentication__SigningKey` instead.

| Variable | Purpose |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER` | Name and user for the local PostgreSQL database (both default to `leave`). |
| `POSTGRES_PASSWORD` | Required local database password, supplied to PostgreSQL and the API, never the frontend. |
| `JWT_SIGNING_KEY` | Required backend-only Base64 signing key (generate 32 random bytes as above); the API fails startup on a missing or invalid key. Changing the key invalidates existing sessions. |
| `DEMO_ACCOUNT_PASSWORD` | Optional local-only password for **new** demo accounts. Omit for the public demo default below, or set to an empty value to skip creating demo accounts. Neither option changes an existing account. |
| `FRONTEND_ORIGIN` | Exact browser origin the API allows through credentialed CORS. Defaults to `http://localhost:3000`; omit the trailing slash. |
| `DECISION_EMAIL_ENABLED` | Defaults to `true` in Compose only. When enabled, use a `localhost` frontend origin, which also supplies the dashboard link. |
| `MAIL_FROM_ADDRESS`, `MAIL_FROM_NAME` | The [local sender](#decision-emails-in-mailpit) defaults to `leave@example.test` and `Leave Management`. |
| `NEXT_PUBLIC_API_BASE_URL` | Browser-facing API origin. Defaults to `http://localhost:8080`. Next.js embeds it at build time; rebuild the frontend after changing it. |

Use `localhost` and the same scheme for the frontend and API URLs; do not mix `localhost` and `127.0.0.1`. These HTTP defaults are for local use only. PostgreSQL initialises its database/user/password on an empty volume; editing those variables later does not update an existing database.

### Build and start

For an existing installation, read the [upgrade procedure](#upgrading-an-existing-database) **before** starting the new version.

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
| Mailpit | [Open the local inbox](http://127.0.0.1:8025) using `127.0.0.1`, not the application hostname. SMTP is not published to the host. |

The frontend and API bind to host loopback only. Next.js serves the page; the browser calls ASP.NET Core directly, which runs a read-only `SELECT 1` for the database health endpoint. There is no Next.js proxy.

To avoid serving requests against an incomplete database, the API applies EF Core migrations and seeds missing reference data and enabled demo accounts before accepting requests. If an endpoint is briefly unavailable just after Compose reports the containers running, check `docker compose logs backend` for **Database migrations and seed completed**. A migration or seed failure stops API startup.

### Decision emails in Mailpit

[Mailpit](https://mailpit.axllent.org/docs/) is a shared, local email viewer for synthetic data. **It does not deliver to real employee inboxes.** Anyone who can open it can read both employees’ messages, including rejection reasons. Keep the application on `localhost` and the inbox on `127.0.0.1`: the host-only authentication cookie covers `/api`, which Mailpit also uses, and ports do not isolate cookies ([K3.8](#k3-8)). Do not enable relaying or forwarding.

1. Follow [both browser workflows](#try-both-browser-workflows) with separate employee and manager profiles. Submit two requests on available dates. Approve one and reject the other with a synthetic explanation.
2. Open [Mailpit](http://127.0.0.1:8025) and match the request numbers and recipients. Compare **HTML**, **Text** and **Raw**. Only the rejection should have an explanation. No message is sent on submission or cancellation.
3. Open **View my leave requests** in the employee profile. Sign in if prompted and compare **My requests** and the relevant year's balance with the email. The link carries no credentials and grants no access of its own.

The [Compose settings](./compose.yaml) explicitly enable capture in `LocalAssessment`. Outside Compose, notifications default to off. Set `DECISION_EMAIL_ENABLED=false` and recreate the backend to turn off attempts. `MAIL_FROM_ADDRESS` and `MAIL_FROM_NAME` set the synthetic sender. The [validated settings](./backend/Notifications/DecisionEmailOptions.cs) require the `LocalMailpit` policy, the internal Simple Mail Transfer Protocol (SMTP) endpoint `mailpit:1025` and the same trusted `localhost` origin as `FRONTEND_ORIGIN`. Only this assessment transport permits plaintext without authentication. No external transport is implemented.

[Mailpit v1.35.1](https://github.com/axllent/mailpit/releases/tag/v1.35.1) stores captures in `mailpit-data` at `/data/mailpit.db`, separate from PostgreSQL. The [retention settings](https://mailpit.axllent.org/docs/configuration/runtime-options/) periodically remove messages beyond 500 or older than seven days. Normal restarts and recreation preserve retained mail. Removing the volume deletes it. The container uses `Indian/Mauritius`.

If the inbox cannot start, `docker compose up -d --build db backend frontend` still starts the core services. Restore capture with `docker compose up -d mailpit`. An absent email is **not** a reason to repeat a decision: check the saved outcome first. The API logs acceptance or a warning with the request reference and trace ID, not message data. See [failure behaviour](#decision-email-verification).

### Upgrading an existing database

**Do not start the new backend against the candidate's existing database without separate approval.** Startup applies migrations automatically. The following procedure is for that later, approved upgrade, not a prerequisite for a fresh installation. Keep the existing project name, configuration and volume. Never remove `leave_postgres-data`.

1. Confirm the intended Compose project and database service with `docker compose ps`. Stop the old frontend, backend and any other writers. Leave only PostgreSQL running. Older writers can reserve the wrong duration.
2. Make a private backup outside the repository. Use the actual configured database and role; the commands below use the documented defaults. Stop on any command failure. Use a new path each time. The archive contains credentials in hashed form and private leave records, so do not commit it or post its contents.

```powershell
docker compose stop frontend backend
$archive = "leave-before-holidays-$([guid]::NewGuid()).dump"
docker compose exec -T db pg_dump -U leave -d leave -Fc -f "/tmp/$archive"
docker compose exec -T db pg_restore --list "/tmp/$archive"
docker compose cp "db:/tmp/$archive" "$HOME/$archive"
Get-FileHash -LiteralPath "$HOME/$archive" -Algorithm SHA256
```

3. Verify the copied archive by restoring it into a **separate, empty, disposable PostgreSQL 18 database**. Copy the file into that test container and run `pg_restore --exit-on-error --no-owner --no-acl -U <test-role> -d <empty-test-database> /tmp/<archive>` there. Compare the user and request counts and ordered records with the source, including balances and calendar rows if those tables already exist. A readable archive listing alone does not establish that the backup can be restored. Keep the verified private copy.
4. Run this [read-only reconciliation report](./docs/balance-preflight.sql) against the intended database. It works before and after the balance table exists. Save the output privately, along with counts and an ordered comparison of the historical requests, including durations, timestamps, versions and decisions. Capture existing balance rows as well.

```powershell
Get-Content -Raw ./docs/balance-preflight.sql | docker compose exec -T db psql -X -v ON_ERROR_STOP=1 -U leave -d leave
```

5. Check the database name and role. **Stop** if the first report lists any conflicting requests, the second reports `STOP`, or any query fails. Investigate before asking for an explicit resolution under [D50](#d50), [D51](#d51) and [D52](#d52). Missing rows are expected on the first upgrade. The report calculates what should be available; it never changes data.
6. With approval and a clean preflight, run `docker compose up -d --build --wait` using the same volume. Check the [health endpoints](#build-and-start) and backend logs. If needed, the earlier balance migration runs first. The [holiday migration](./backend/Data/Migrations/20261220231420_AddPublicHolidays.cs) adds only the calendar table and its constraints. The repeatable seed adds missing dates, but a different name or unexpected date stops startup for review. The initialiser checks each employee in a separate transaction before this instance serves requests. A later failure can leave the migration and earlier employees' valid rows committed. Resolve the conflict rather than dropping the table or restarting an old writer. A subsequent startup rechecks those rows without deducting again.
7. Repeat the report. Expect no conflicting requests and only `consistent` allocations. Confirm that the original users, requests and existing balances are unchanged. Compare the ordered dates and names with the [reviewed calendar](#mauritius-public-holidays) using `SELECT holiday_date, name FROM public_holidays ORDER BY holiday_date;`. Verify both years as each employee and repeat after a restart. If verification fails, stop writers and retain the source volume and backup. Investigate on a separate restored copy before authorising any repair or recovery. Do not overwrite the original database as a shortcut.

### Seeded test users

For local testing, Compose defaults to the public password `LeaveDemo-Local-2026!` for these  local accounts. The database stores only ASP.NET Core Identity password hashes.

| Role | Email |
|---|---|
| Employee 1 | `employee1@example.test` |
| Employee 2 | `employee2@example.test` |
| Manager | `manager@example.test` |

The seed also adds the `Annual` and `Sick` leave types and the [holiday calendar](#mauritius-public-holidays). It does not create requests. Run `docker compose restart backend` to rerun the seed without resetting data. Existing users and leave types are matched by email and type code; no rows are overwritten. To apply a changed environment value, recreate the backend with `docker compose up -d backend`; a new password only applies to accounts created after the change.

Open `/login` in a fresh browser profile. Sign in, refresh and check the name, email and role. Try the other role’s URL (`/employee` or `/manager`); expect your own home instead. **Sign out** before switching accounts. A guest opening either URL should return to sign-in. The former health button is replaced by sign-in; use the API health links above for diagnostics.

### Try the employee interface

1. Sign in as Employee 1. In **My requests**, check the balances for the selected year, select **New request**, choose Annual or Sick and select **Full day**. Choose the start and end in the calendar, or choose **Use this day** for one date. Select an inclusive range with at least one working day, starting today or later in Mauritius, within 2026 or 2027. The start date selects the form's balance year. Changing the dashboard year does not filter the request history.
2. Select **Submit request**. Check the success message and the new Pending row. Open it to see the saved duration and submission time. If the outcome is uncertain, refresh **My requests** before considering another submission.
3. To test cancellation, open a different Pending request. Select **Cancel request**, then **Keep request** or press Escape. Reopen the dialog and select **Confirm cancellation**.
4. Refresh the list and check that the status is Cancelled. Check that the request has left the manager queue, then submit the same dates again as the owner.
5. Sign out and follow the [manager steps](#try-both-browser-workflows). **Refresh** rereads the current view; decisions are not pushed live.

### Try both browser workflows

1. **Approval:** Submit as Employee 1 using the steps above. Note the dates and request number, confirm Pending, then sign out. Sign in as Manager. In **Pending requests**, open the matching employee and request, check the dates and saved working days, and select **Approve**. Press Escape to verify dismissal, then reopen and select **Confirm approval**.
2. Open **Decision history**, select **Approved** and open the request. Check the saved Approved outcome, manager ID and Mauritius decision time and that the row leaves the queue. Sign out, sign back in as Employee 1 and open the request. Expect **Approved**, the manager ID and decision time in Mauritius, with no rejection reason.
3. **Rejection:** Sign out and submit different dates as Employee 2. Check Pending, sign out, then sign in as Manager and open that request. Select **Reject**, try **Confirm rejection** with only spaces and check the inline error. Enter a reason suitable for the employee, then confirm. Open **Decision history**, filter by **Rejected** and open the request. Verify the saved Rejected outcome, reason, manager ID, Mauritius time and queue removal. Sign out and sign back in as Employee 2. Open the row and check **Rejected**, the reason, manager ID and time.
4. **Optional stale review:** In two independent browser profiles, open the same new Pending request as Manager. Decide in one, then confirm in the other. Expect a conflict and a fresh queue, not a second decision. If a write cannot be confirmed, check the refreshed queue and reopen the request if still Pending. Absence is not proof of which decision won.

Keep both origins on `localhost`, not a mix of `localhost` and `127.0.0.1`. If session verification fails, check the API health, allowed origin and browser cookie settings, then **Retry**. If sign-out is unconfirmed, do not assume the session is closed; retry or reload to check it.

### Authentication API

The examples use the default local ports. The API checks authentication (who the caller is) separately from authorisation (what the caller may do).

| Endpoint | Access and result |
|---|---|
| `POST /api/auth/login` | Guests submit `email` and `password` as JavaScript Object Notation (JSON). CSRF checks still apply. Success returns public account details and sets the cookie. Invalid credentials produce a generic 401. |
| `GET /api/auth/me` | The API uses the verified account ID to read `id`, `displayName`, `email` and `role` from the database. It returns 401 if the session is missing or invalid, the account no longer exists or its role has changed. |
| `POST /api/auth/logout` | Authenticated and CSRF-protected. Deletes the matching cookie and returns 204. An expired session returns 401; the frontend clears its local state on 401, and does not treat a 403 or network failure as confirmed logout. |

**Access and identity.** The API protects endpoints by default. Login and the two health checks are public. Neither role inherits the other's permissions. The API uses signed claims rather than a role or account ID supplied by the client.

The API normalises the email address but preserves spaces in the password. It verifies the stored hash with `PasswordHasher` and upgrades supported older hashes after successful verification. Errors use ProblemDetails with a trace ID. Logs record outcomes rather than credentials or request bodies.

**Session lifetime.** The API signs the JWT using HS256 (a shared-key signature) and sends it only in the host-only `leave_auth` cookie. The cookie uses HttpOnly, SameSite=Lax and Path=/api. The API rejects the token at its 60-minute expiry (`exp`) without a grace period. It does not accept a bearer token in a header. Responses use `Cache-Control: no-store` to prevent caching.

**Request checks, in order.** The browser calls the API directly with `credentials: "include"`. A trusted preflight does not require authentication. For unsafe methods (those that can change state), the API checks:

1. Does the request contain the exact configured `Origin` and `X-CSRF-Protection: 1`? A missing or invalid value returns 403.
2. If the endpoint is protected, is the session valid? Missing authentication returns 401.
3. Does the role permit the action? An insufficient role returns 403.

Add new methods explicitly to the CORS allowlist as endpoints are introduced. Keep the unsafe-method check in place.

Compose and the host-run HTTP profile explicitly select `LocalAssessment` and opt into non-Secure cookies over loopback HTTP. Outside this exception, configure an HTTPS frontend origin and serve the API over HTTPS with a trusted certificate; HTTP API traffic is refused and cookies are Secure. Keep the frontend and API on the same hostname and scheme. Production does not create demo accounts; never reuse a demo database for production. See [K3](#k3) for the assessment trade-offs.

**Direct API check (PowerShell at default ports):** Use a disposable in-memory cookie jar. The example ends by signing out. For the leave checks below, pause after the current-user request or sign in again. Substitute the configured frontend origin and the local demo password if overridden.

```powershell
$api = 'http://localhost:8080'
$headers = @{ Origin = 'http://localhost:3000'; 'X-CSRF-Protection' = '1' }
$credentials = @{ email = 'employee1@example.test'; password = 'LeaveDemo-Local-2026!' } | ConvertTo-Json
Invoke-RestMethod "$api/api/auth/login" -Method Post -ContentType 'application/json' -Headers $headers -Body $credentials -SessionVariable leaveSession
Invoke-RestMethod "$api/api/auth/me" -WebSession $leaveSession
Invoke-WebRequest "$api/api/auth/logout" -Method Post -Headers $headers -WebSession $leaveSession -UseBasicParsing | Select-Object StatusCode
```

Repeat with the manager and confirm `/api/auth/me` returns 401 after logout. Omit either CSRF header on an unsafe request and expect 403. Do not print cookie values or dump the jar as QA evidence.

### Mauritius public holidays

**Calendar checked on 21 December 2026.** The [reviewed seed](./backend/Data/PublicHolidaySeed.cs) covers 15 distinct dates in 2026 and 16 in 2027, including weekends. Each year has ten weekday exclusions on the published dates. The candidate independently checked the amended 2026 list, the 2027 list and the additional-day communiqué. The agent rechecked the [Prime Minister’s Office publications](https://pmo.govmu.org/SitePages/ViewCommunique.aspx) against the database before handover.

- [General Notice 611 of 2026](https://pmo.govmu.org/Communique/GN_No._611-Amendment_to_Public_Holidays_2026.pdf), dated 25 May and posted on 3 June 2026, supersedes the original date for Ganesh Chaturthi. Use Tuesday 15 September, **not** 16 September.
- [Government Gazette 59, 13 August 2026, Act 13, section 46 and Eighth Schedule](https://mauritiusassembly.govmu.org/mauritiusassembly/wp-content/uploads/2026/08/Act1326.pdf) amended the Sunday rule. The [2 October 2026 communiqué](https://pmo.govmu.org/Communique/Communiqu%C3%A9_PMO_Public%20Holiday.pdf) adds Monday 9 November following Divali. Do not apply this retrospectively to February or generate substitutes for Saturdays.
- [General Notice 1088 of 2026](https://pmo.govmu.org/Communique/Public_Holidays_2027.pdf), dated 31 August and posted on 2 October 2026, includes Monday 6 September 2027 following Ganesh Chaturthi. The two Monday descriptions below are explanatory labels, not additional festival names. The notices use different spellings for Ugaadi and Ougadi.
- Both notices qualify Eid-Ul-Fitr by moon visibility. [Local reporting on 19 March 2026](https://defimedia.info/eid-ul-fitr-celebree-ce-samedi-21-mars-maurice) corroborates 21 March 2026. No separate final government sighting notice was located. **10 March 2027 remains provisional** ([D53](#d53)); the API sends the qualifier separately. The older 2026 portal link returned 404. The amended notice was available. The posted dates above are PMO publication records, not inferred Gazette issue dates. No further applicable change was found in the sources checked; this does not rule out later announcements.

| Mauritius date | Day | Observance or explanatory label |
|---|---|---|
| 2026-01-01 | Thursday | New Year |
| 2026-01-02 | Friday | New Year |
| 2026-02-01 | Sunday | Abolition of Slavery; Thaipoosam Cavadee |
| 2026-02-15 | Sunday | Maha Shivaratree |
| 2026-02-17 | Tuesday | Chinese Spring Festival |
| 2026-03-12 | Thursday | Independence Day and Republic Day |
| 2026-03-19 | Thursday | Ugaadi |
| 2026-03-21 | Saturday | Eid-Ul-Fitr |
| 2026-05-01 | Friday | Labour Day |
| 2026-08-15 | Saturday | Assumption of the Blessed Virgin Mary |
| 2026-09-15 | Tuesday | Ganesh Chaturthi |
| 2026-11-02 | Monday | Arrival of Indentured Labourers |
| 2026-11-08 | Sunday | Divali |
| 2026-11-09 | Monday | Public holiday following Divali (display label) |
| 2026-12-25 | Friday | Christmas |
| 2027-01-01 | Friday | New Year |
| 2027-01-02 | Saturday | New Year |
| 2027-01-22 | Friday | Thaipoosam Cavadee |
| 2027-02-01 | Monday | Abolition of Slavery |
| 2027-02-06 | Saturday | Chinese Spring Festival |
| 2027-03-06 | Saturday | Maha Shivaratree |
| 2027-03-10 | Wednesday | Eid-Ul-Fitr (provisional) |
| 2027-03-12 | Friday | Independence Day and Republic Day |
| 2027-04-07 | Wednesday | Ougadi |
| 2027-05-01 | Saturday | Labour Day |
| 2027-09-05 | Sunday | Ganesh Chaturthi |
| 2027-09-06 | Monday | Public holiday following Ganesh Chaturthi (display label) |
| 2027-10-29 | Friday | Divali |
| 2027-11-01 | Monday | All Saints Day |
| 2027-11-02 | Tuesday | Arrival of Indentured Labourers |
| 2027-12-25 | Saturday | Christmas |

**How a deduction works.** Under the employee lock, the [request service](./backend/Leave/LeaveRequestService.cs) reads all 31 rows once, checks the count and every date/name pair against the reviewed seed, then supplies the selected year to the [pure calculator](./backend/Leave/LeaveCalculator.cs). The date key prevents duplicates. This small, fixed read detects missing dates even outside the requested range. A mismatch anywhere blocks both calendar reads and new submissions with a safe 500 rather than a false estimate or reservation. It does not prevent a refund based on saved data. The API never uses the seed as a fallback for a failed query.

The calculator counts inclusive weekdays and subtracts only distinct weekday holidays within the range. A Sunday holiday is already excluded; a separately published Monday is excluded in its own right. Calendar overlap still includes both dates ([D41](#d41)). For example, 11–12 and 12–15 March 2027 each cost one working day but cannot both be active for one employee. The [form](./frontend/src/components/leave-form.tsx) uses the same database calendar and compares ISO dates without converting them to the device’s local time. No browser estimate is submitted.

**Correcting a notice.** Confirm the new official publication and record its date and scope. Identify affected periods for review without changing them. Stop all writers and follow the [verified-backup procedure](#upgrading-an-existing-database). Review a new targeted migration that checks the expected old values, updates only the affected reference rows and fails on unexpected conflicts. Update the seed, provisional annotation and test expectations in the same release. Test on a restored copy before deployment. Compare historical requests and balances before and after, refresh open forms and verify a new calculation. Never rerun the calculator over saved charges ([D54](#d54)). There is no synchronisation service, holiday editor or automatic extension into another year.

### Employee requests API

[Issue #9](https://github.com/aspyring/leave/issues/9) uses the existing Employee policy and API-owned cookie. The employee ID comes from the validated JWT subject, never from request data.

| Endpoint | Success |
|---|---|
| `POST /api/employee/requests` | 201 with the saved request and a detail `Location` header |
| `GET /api/employee/requests` | 200 with only the signed-in employee's requests, newest first (ID breaks timestamp ties); `[]` if empty |
| `POST /api/employee/requests/{id}/cancel` | `{"reviewedVersion":1}` → 200 with the committed Cancelled request; use the version shown in the opened detail |
| `GET /api/employee/requests/{id}` | 200 for an owned request; the same 404 for a missing or foreign-owned ID |
| `GET /api/employee/balances?year=2027` | 200 with Annual and Sick allocations for the signed-in employee only, in that order. |
| `GET /api/employee/public-holidays?year=2027` | 200 with the [verified calendar](#mauritius-public-holidays) in ascending date order. Each item contains a date-only string, a name and a Boolean qualifier, for example `{"date":"2027-03-10","name":"Eid-Ul-Fitr","provisional":true}`. |

**Balance response.** For example, after reserving five Annual days:

```json
[
  {"leaveTypeCode":"Annual","calendarYear":2027,"allocatedDays":22,"remainingDays":17},
  {"leaveTypeCode":"Sick","calendarYear":2027,"allocatedDays":15,"remainingDays":15}
]
```

The server takes identity from the authenticated session, not an employee parameter. Missing, malformed or unsupported years return 400. An unauthenticated caller receives 401 and a manager receives 403. A read never creates an allocation. If a supported row is missing or inconsistent, the API returns a safe error rather than inventing a figure. The interface can retry the balance lookup without hiding request history.

A displayed balance is a snapshot, not a guarantee. The API rechecks availability after taking the lock. It accepts the exact remaining duration. Insufficient leave returns 400 with the requested and available amounts in `errors.leaveTypeCode`; an unsupported request year returns 400 in `errors.startDate`. An overlap or a stale decision still returns 409. Use **Refresh** to see another session's changes.

**Holiday preview.** The employee endpoint uses the same cookie, role policy, year validation and `no-store` policy as the balance read. The form loads each of the two supported years separately. Browsing a month changes the holiday summary, not the request or its balance year. If loading fails, **Retry holidays** repeats only the read. Both estimates disappear; an independently loaded current balance remains visible. Valid dates may still be submitted for an authoritative check. A failed read is never interpreted as a calendar with no holidays ([D55](#d55)).

Creation accepts `leaveTypeCode` (`Annual` or `Sick`), `startDate` and `endDate` (ISO `yyyy-MM-dd`), and an optional `dayPart`. Omitting it preserves `FullDay` for older clients. The only other values are `Morning` and `Afternoon`. Explicit nulls, numbers and unknown names return 400. For example:

```json
{"leaveTypeCode":"Annual","startDate":"2027-03-11","endDate":"2027-03-11","dayPart":"Morning"}
```

In the form, choose **Half day**, a working date and an explicit period. Switching modes clears the period and retains only a compatible single date. **Refresh availability** reloads the signed-in employee’s bookings and balances. The calendar marks booked halves with AM or PM and full occupancy with ×. A diamond marks holidays, an asterisk identifies provisional dates and dotted underlines distinguish weekends. Read the named holidays below the grid. A failed lookup is not proof that a date is free.

The API rejects unknown JSON properties, invalid dates, a start before today in Mauritius, cross-year ranges, boundary dates that the PostgreSQL provider (Npgsql) treats as infinity, and ranges with no working days (400). After checking date bounds, past starts and cross-year ranges, it now checks supported years before zero days or overlap. For example, Saturday 1 January 2028 returns the year error rather than a weekend error. It saves the validated period, its charge, Pending status, version 1 and UTC timestamps. A full day uses the inclusive weekday count less distinct weekday holidays. A half requires identical dates and a count of one before the API charges 0.5.

Leave request responses contain the request ID, type code, dates, day part, persisted duration/status, timestamps, version and any saved decision fields (`decidedById`, `decidedAt`, `rejectionReason`); they omit the employee ID and credentials.

**Cancellation ([#15](https://github.com/aspyring/leave/issues/15)).** Send only a positive integer `reviewedVersion`. Missing, malformed or extra fields return 400. The same cookie, CSRF, role and no-store rules apply. Missing and foreign IDs both return 404. A terminal state or changed version returns 409. [R19](#r19) and [D22](#d22) explicitly require a reviewed version for manager decisions; this endpoint uses the same precondition so confirmation cannot silently target changed Pending details. Never retry with a newer version automatically.

**Why cancellation waits.** The service locks the employee row identified by the JWT and checks the current role. Only after waiting does it load the request by owner and ID for EF Core to track. This separate query uses PostgreSQL's Read Committed isolation level: it sees changes committed before the query began.

Cancellation retains the original row and creation time. It increments the version once, updates `updatedAt` in UTC and leaves the manager, decision time and reason null. One database context saves and commits the change before reporting success. An early return ends the transaction without committing. A failed or suppressed update is not a 409 unless the state actually changed. Cancellation of a Pending request restores its stored duration in the same transaction ([R7](#r7)).

**Why submission uses the same lock.** Two simultaneous submissions could otherwise both see the dates as free. The API runs a parameterised `FOR UPDATE` on the employee's user row in a Read Committed transaction. A separate query after the lock sees the previous writer's committed changes. The API checks the account role, dates, periods, overlaps and available leave inside the transaction and returns 201 only after commit.

Pending and Approved requests block overlapping calendar dates across leave types, even a shared weekend date (409). Only opposite halves on one date are compatible ([D41](#d41)). Rejected and Cancelled requests do not. This change introduced neither schema changes nor automatic transaction retries.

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

[Issue #10](https://github.com/aspyring/leave/issues/10) implements the shared queue for **any** manager ([D3](#d3), [R1](#r1), [UC-08](#uc-08), [UC-09](#uc-09), [UC-10](#uc-10)). Use a separate manager cookie jar. As for submissions, POST requires the exact configured `Origin` and `X-CSRF-Protection: 1` before authentication. Invalid CSRF → 403; missing/expired session → 401; Employee → 403. Responses are no-store.

| Endpoint | Input and result |
|---|---|
| `GET /api/manager/requests/pending` | 200, all Pending requests, oldest creation first then lowest ID; `[]` if empty |
| `GET /api/manager/requests/history` | 200 with all Approved and Rejected requests across managers, newest decision first, then highest request ID. An empty history returns `[]`. |
| `GET /api/manager/requests/{id}` | 200 for a Pending request; 404 if absent or terminal. This is not a history endpoint. |
| `POST /api/manager/requests/{id}/approve` | `{"reviewedVersion":1}` → 200 with committed Approved outcome |
| `POST /api/manager/requests/{id}/reject` | `{"reviewedVersion":1,"reason":"Coverage unavailable"}` → 200 with committed Rejected outcome |

Pending reads include request ID, employee ID and display name, type code, dates, day part, duration, status, creation/update times and version.

For [#47](https://github.com/aspyring/leave/issues/47), each history entry contains `employeeId`, `employeeDisplayName`, `managerDisplayName` and a nested `request` in the existing decision response format. Names reflect current accounts; the saved manager ID, decision time, reason, period and duration come from the request. Pending and Cancelled rows never appear. Opening details uses that snapshot, not the Pending-only detail route.

Submit the **version actually reviewed**, not a hard-coded 1. Missing, non-integer or non-positive versions, unknown properties, and rejection reasons that are missing, blank or contain a null character (NUL) return 400. The API trims the reason. Approval accepts no reason.

A missing request returns 404 on decision; a stale version or terminal state returns 409. Reload the queue and review the current details before any new decision. Do not automatically retry after a conflict or uncertain failure.

**How a decision is saved.** The service first retrieves only the owner's ID. It locks that employee's row as for submission, rechecks the signed-in manager's role and only then loads the request for tracking. It checks the owner, Pending status and reviewed version. EF Core uses the original version as a concurrency token: the update must still match that version.

The service saves once, using one database context and one Read Committed transaction. It reports success only after commit. Early exits dispose of the transaction. A timeout or unrelated write failure returns a safe 500 rather than a misleading stale-decision error.

The result uses the employee request response shape. Every decision stores the manager ID from the validated subject, the same UTC instant for `decidedAt` and `updatedAt`, the reason only for rejection, and version + 1. The owner's existing list/detail reads return the saved outcome. [#16](https://github.com/aspyring/leave/issues/16) originally showed a temporary receipt. The manager now sees a short notification and can reopen the outcome in [Decision history](#manager-history-verification). See [both roles](#issue-16-decision-metadata-verification). [R14](#r14), [D39](#d39) and the existing database checks require persistence **with** the decision, not in a later write.

**Manual check:** Use the isolated setup above with distinct sessions. Submit as each employee, inspect both queue details as manager, then send the two different actions using the corresponding versions. Try a blank reason, a stale version, an employee decision and a repeat decision. Compare the saved fields in PostgreSQL with each owner's list/detail after fresh sign-in and again after a non-destructive restart. See [#10 evidence](#issue-10-manager-endpoint-verification).

### Stop and reset

```powershell
docker compose down       # stops containers, keeps data
```

The PostgreSQL 18 named volume mounts at `/var/lib/postgresql`, which contains its version-specific data directory. Use ordinary `down` to preserve it. The `-v` option deletes both application and captured email data and must not be used for an upgrade.

### Tests

The [final regression](#q20-build) records the locked Release checks and counts. Use only the [isolated fixture](#q20-journeys) for the mutating browser run. The [load exercise](#q20-performance) requires a different empty stack.

For the browser checks, see [running the accessibility regression](#running-the-accessibility-regression). The optional browser harness targets an isolated installation, not the default development ports.

Host build checks, using the SDK in [global.json](./global.json) and Node.js 24.13.0:

```powershell
dotnet restore backend/Leave.Api.csproj --locked-mode
dotnet build backend/Leave.Api.csproj --no-restore
dotnet tool restore
dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/Leave.Api.csproj
cd frontend
npm ci
node --test *.test.mjs
npm run lint -- --max-warnings 0
npm run build
npm run typecheck
```

With Docker running in Linux-container mode, run the [D33](#d33) PostgreSQL-backed suite from the repository root. It starts its own disposable database; the Compose stack does not need to run. The [SMTP test](./backend.tests/MailpitIntegrationTests.cs) also starts a disposable Mailpit container with temporary loopback ports for the host test process. It never uses the development inbox.

```powershell
dotnet restore backend.tests/Leave.Api.Tests.csproj --locked-mode
dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release
```

See [#8](#issue-8-authentication-verification), [#9](#issue-9-employee-request-verification) and [#10 evidence](#issue-10-manager-endpoint-verification) for coverage and remaining manual QA.

### Infrastructure verification

Initial infrastructure verification was performed on 2026-12-18 from the working tree on `main` (base [`eae992e`](https://github.com/aspyring/leave/commit/eae992e)). See the separate clean-checkout results below for the later persistence implementation.

| Check | Observed result |
|---|---|
| Build and versions ([QA41](#qa41)) | Local backend build, frontend lint, production build and strict type check passed. Both container builds passed with lockfiles. .NET SDK 10.0.404 (C# 14 default), ASP.NET Core 10.0.15, Npgsql 10.0.4, Node.js 24.13.0, Next.js 16.5.3, React 19.3.1, TypeScript 5.9.3, Tailwind CSS 4.3.5 and PostgreSQL 18.7. shadcn/ui was initialised with CLI 4.24.1. |
| Startup and exposure ([QA26](#qa26), infrastructure subset) | All services started. Frontend and API published only on `127.0.0.1`; PostgreSQL was healthy and had no published port. |
| Connectivity ([QA42](#qa42), infrastructure subset) | Browser health check reached the API directly. A request with the configured origin received credentialed CORS headers; a different localhost port did not. With PostgreSQL stopped, API liveness stayed at HTTP 200 and the database probe returned HTTP 503. After restart the probe returned HTTP 200. |
| Persistence ([QA9](#qa9), infrastructure subset) | Wrote a disposable PostgreSQL marker row, ran `docker compose down` and `docker compose up -d --wait --wait-timeout 120`, read the same marker, then removed the probe table. No leave data was tested. |

### Clean-checkout verification

**Mandatory regression, 2026-12-18:** The agent used a separate clean local clone at the then-verified upstream revision [`74b97ea`](https://github.com/aspyring/leave/commit/74b97ea), with Compose project `mvp7418`, a fresh volume and the default ports. The example alone failed configuration as expected (empty signing key). After the agent set a disposable PostgreSQL password and generated 32 random bytes as above, configuration, both image builds and the documented startup succeeded.

Only ports 3000 and 8080 on 127.0.0.1 were published. Both health checks returned `ok`. All three demo accounts could sign in, and the browser, direct API and database checks succeeded. No extra setup was necessary, but the API needed time to initialise. This checks the tracked files, not a fresh remote download or cold image cache.

After `docker compose down` and `docker compose up -d --wait --wait-timeout 120`, one InitialLeaveSchema migration remained; ordered full-row checksums matched for 3 users, 2 types and 7 requests including decisions. [Owner after restart](./docs/evidence/mvp-restart.png). Later checks added two requests. The final `down` retained the isolated volume. The development database was not reset.

**Historical setup check:**

| Item | Result |
|---|---|
| Date and revision | 2026-12-18, local clone of [`f2441cb`](https://github.com/aspyring/leave/commit/f2441cb) |
| Commands run | Copied the example environment, set a disposable database password, ran `docker compose config --quiet` and `docker compose up -d --build --wait --wait-timeout 120`. Used a separate project with loopback ports 23000/28080 to avoid the running development stack. |
| What worked | Both images built; frontend HTTP, API liveness, database health and matching CORS origin worked. PostgreSQL had no published port. The empty volume acquired one migration, two employees, one manager and two leave types. |
| What was not verified | A fresh clone using the default host ports, sign-in and end-to-end leave workflows. |

---

## 3. Plan

I confirmed [D1](#d1)–[D36](#d36) on 17 December 2026, before implementation. I’ve kept that plan here so you can compare the original [requirements](#39-requirements) with what was delivered. At that point, implementation, source checks and verification were still ahead. See [changes to the plan](#38-changes-to-the-plan) for later decisions and [scope boundaries](#scope-boundaries-and-open-decisions) for outstanding questions.

### 3.1 Journey map

I started with what each person needs to do after signing in. Employees need to find their own requests. Managers need to see which requests are waiting for a decision. That led me to separate dashboards with a shared layout ([D30](#d30)) and consistent feedback ([D31](#d31)). The [priorities](#35-priorities) below determine which optional steps are in scope.

| Step | Employee | Manager | What is saved |
|---|---|---|---|
| Sign in | Enter credentials; land on employee dashboard | Enter credentials; land on manager dashboard | Existing seeded identity; authenticated session established |
| Submit a request | Choose type and valid dates, review day count, submit; receive success feedback | - | Pending request and reservation for the requested year |
| Review pending requests | View own requests and their status; view yearly balances | Open shared pending queue and request details | No state change |
| Edit or cancel | Edit own pending request if editing is delivered; confirm cancellation | Reload details if another user changes the request | Valid edit or cancellation; reservation adjusted/restored if applicable |
| Decide (approve / reject) | - | Review current details, confirm decision; enter non-blank reason for rejection | Status, deciding manager, timestamp and rejection reason; approval keeps the reservation and rejection releases it |
| See the outcome later | Sign in again; see saved status and rejection reason where applicable | Review shared decisions by outcome | Existing decision remains available |
| Recover from failure | Correct validation errors; retry only where safe; sign in again on expiry | Reload and review after conflict; confirm again before deciding | Failed operations do not partially update requests or balances |

Planned screens and feedback are described in [section 6](#6-the-journey); verify with [QA46](#qa46) and [QA47](#qa47).

### 3.2 Open questions and my answers

These are the assumptions I made where the brief left room for interpretation. The answers describe the product I planned. [Balances](#leave-balance-verification) and [holiday exclusion](#public-holiday-verification) are implemented. [Manager history](#manager-history-verification) is implemented. The original editing proposal is now [out of scope](#d63).

| # | Open question | My answer / assumption | Why |
|---|---|---|---|
| <a name="q1"></a>Q1 | Can an employee cancel a pending request? | Yes, while it is still pending. A decided request cannot be cancelled. | This lets employees withdraw a request they no longer need while keeping decided outcomes final. |
| <a name="q2"></a>Q2 | Do weekends and public holidays count as days taken? | I would exclude both weekends and Mauritian public holidays. The original MVP excluded only weekends; [holiday exclusion](#public-holiday-verification) followed. | Days taken should reflect the working days actually missed and we assume that weekends are not working days. |
| <a name="q3"></a>Q3 | Can requests overlap, and can past dates be requested? | No to both: overlapping requests and requests that start in the past are blocked. | This prevents double-counting and backdating. |
| <a name="q4"></a>Q4 | Is a reason required when a manager rejects? | Yes, a reason is required. | Employees can return later and understand why a request was rejected. |
| <a name="q5"></a>Q5 | Is there a leave balance, and what happens at zero? | Each type and year has a separate balance. Submission reserves days, and rejection or cancellation restores them. At zero, no further positive duration can be reserved. | Reserving days prevents two Pending requests from spending the same allowance. |
| <a name="q6"></a>Q6 | Which manager decides: any manager, or the employee's own? | Any manager can decide any pending request. | With one shared queue, there are no reporting lines to maintain. |
| <a name="q7"></a>Q7 | Are half days or leave types supported? | The two types are annual and sick leave. I planned separate balances and the option to take 0.5 of a working day. | The [allocation assumptions](#a1) explain the amounts. Half days would make balances fractional. |
| <a name="q8"></a>Q8 | Can managers request leave for themselves? | No, only employees request leave. | This avoids a manager deciding their own request and keeps the access model simple. |
| <a name="q9"></a>Q9 | What happens for dates outside the years with seeded holidays? | Requests are only accepted within 2026 or 2027; cross-year requests are rejected. | This prevents a missing holiday list from silently changing the count. |
| <a name="q10"></a>Q10 | How does an employee pick a half day? | Only as a single-day request, either morning or afternoon. A multi-day request always covers whole days. | This keeps the day count and overlap rules simple. |
| <a name="q11"></a>Q11 | Can an employee edit a pending request? | I would allow an employee to edit their own request while it is pending. | An employee who picked the wrong date should not have to cancel the request and start again. |
| <a name="q12"></a>Q12 | What does a manager see beyond requests waiting for a decision? | I proposed a history of approvals and rejections alongside the pending queue. | Managers can check earlier outcomes without asking employees. |
| <a name="q13"></a>Q13 | Can a request contain no working days? | No. Reject it with clear feedback. | No working time would be missed. |
| <a name="q14"></a>Q14 | How are yearly balances handled? | Each employee has a separate allocation for each leave type and year. There is no accrual or carry-over. Requests cannot span years. | This avoids splitting deductions between years. |

### 3.3 Assumptions

| ID | Assumption | Impact if wrong |
|---|---|---|
| <a name="a1"></a>A1 | The employees are assumed to qualify for 22 Annual and 15 Sick days per calendar year. These amounts are assessment defaults, not a full statutory entitlement calculation. | Eligibility, part-time calculations, accrual and accumulation could change actual entitlement. |
| <a name="a2"></a>A2 | Managers share one review queue: any manager can see and decide any pending request. | If managers were scoped to teams, the data model would need a manager-to-employee link and the API an extra check. |
| <a name="a3"></a>A3 | Mauritian public holidays are stored as a seeded list of dates for the years the exercise covers (2026 and 2027; [official sources and dates](#mauritius-public-holidays)). | Incorrect or incomplete seed dates would produce inaccurate day counts; unsupported years are rejected. |
| <a name="a4"></a>A4 | Three users are seeded: 2 employees and 1 manager, the minimum the brief requires. | The any-manager rule cannot be shown with a second manager; add a seeded user if needed. |

**Source for [A1](#a1).** The check on 17 December 2026 used only secondary summaries. On 19 December the agent checked pages 33–34 of the Ministry of Labour's [Workers’ Rights Act 2019, consolidated as at 9 August 2025](https://labour.govmu.org/Documents/Legislations/THE%20WORKERS%20RIGHTS%20Act%202019/A%20Consolidated%20Version%20of%20the%20Workers%27%20Rights%20Act%202019%20as%20at%209%20August%202025.pdf). The [official legislation portal](https://lawsofmauritius.govmu.org/portal/viewlegislationdocument/web/?docnumber=QWN0IDIwIG9mIDIwMTk%3D&doctitle=&doctype=act) was also consulted. For qualifying workers other than part-time workers, sections 45(1) and 46(1)(a) provide 20 working days of annual leave and 15 working days of sick leave on full pay respectively, after twelve consecutive months with the same employer, for subsequent qualifying twelve-month periods. Section 45(2) provides two additional days. Grouping those with Annual leave is an assessment choice.

**Limits of the comparison.** The application uses calendar years, not service anniversaries. It omits shorter periods of leave, earlier monthly entitlement and pro-rata calculations (sections 45(3)–(5) and 46(2)–(3)). It does not model payment or accumulation of unused annual leave under section 45(8). In particular, the no-carry-over rule differs from the accumulation of unused sick leave under section 46(1)(b) and its use under section 46(4). Other enactments, agreements and awards may apply under section 45(11). The review did not establish the effect of every later amendment or sector-specific instrument through December 2026. This is not a claim of statutory compliance.

### 3.4 Proposed rules

These are proposals for the exercise, not company policy. The role, state, date and integrity rules are mandatory. The following conditions explain which parts depend on optional features. See [priorities](#35-priorities) and [requirements](#39-requirements).

- **Balances:** [FR-08](#fr-08) activates the balance check in [R3](#r3), the allocations in [R4](#r4) and the reservation rules in [R7](#r7).
- **Holidays:** [R6](#r6) always excludes weekends. [FR-09](#fr-09) adds holiday exclusions and the coverage restriction in [R9](#r9).
- **Other options:** [FR-12](#fr-12) activates the half-day clauses in [R5](#r5) and [R10](#r10). [FR-11](#fr-11) enables edits under [R11](#r11). Only the history part of [R12](#r12) depends on [FR-10](#fr-10).

| ID | Rule | Planned enforcement | Rationale |
|---|---|---|---|
| <a name="r1"></a>R1 | Any manager can approve or reject any pending request; employees cannot decide. | API (role check) and UI | Matches [Q6](#q6); employees must never reach the decision actions. |
| <a name="r2"></a>R2 | Rejecting a request requires a non-empty reason. | API validation and UI | Matches [Q4](#q4). |
| <a name="r3"></a>R3 | Each request is for one leave type (annual or sick) and is checked against the remaining balance of that type and calendar year. | API and UI | Matches [Q7](#q7) and the balance feature. |
| <a name="r4"></a>R4 | For each supported calendar year, each employee receives 22 annual days and 15 sick days (see [A1](#a1)). | Seed data | Matches [A1](#a1). |
| <a name="r5"></a>R5 | A new request is blocked if it starts in the past or overlaps another pending or approved request of the same employee. Rejected and cancelled requests do not count. Inclusive calendar date ranges are compared, even if their intersection contains only a non-working date; opposite single-day halves remain compatible when half days are delivered. | API and UI | Matches [Q3](#q3) and [Q7](#q7); [D41](#d41). |
| <a name="r6"></a>R6 | Days taken are the working days in the range, excluding weekends and Mauritian public holidays under [FR-09](#fr-09). | API and UI | Matches [Q2](#q2); the API and UI must show the same number. |
| <a name="r7"></a>R7 | Days are reserved from the balance when a request is submitted. Approval does not deduct them again. Rejection or cancellation restores the saved duration exactly once. | API | Matches [Q5](#q5). |
| <a name="r8"></a>R8 | Only employees can submit requests; managers can only decide them. | API (role check) and UI | Matches [Q8](#q8). |
| <a name="r9"></a>R9 | Requests are only accepted for dates within 2026 or 2027, as covered by the seeded holiday list; other dates are rejected with a clear message. | API and UI | Matches [Q9](#q9). |
| <a name="r10"></a>R10 | Half days are supported only as a single-day request (morning or afternoon) and count as 0.5 of a working day; balances are tracked in half-day steps. | UI, API and DB | Matches [Q7](#q7) and [Q10](#q10); the balance column must hold 0.5 steps. |
| <a name="r11"></a>R11 | An employee can edit their own request only while it is pending. An edit is validated like a new request and the reserved balance is adjusted. | API and UI | Matches [Q11](#q11). |
| <a name="r12"></a>R12 | Managers can see pending requests and a history of decided (approved or rejected) requests. | API and UI | Matches [Q12](#q12). |
| <a name="r13"></a>R13 | Employees may cancel only their own pending requests; decided and cancelled requests are terminal. | API and UI | Matches [Q1](#q1) and the required lifecycle. |
| <a name="r14"></a>R14 | Each approval or rejection records the deciding manager and the decision timestamp. | API and DB | Supports a durable, traceable outcome. |
| <a name="r15"></a>R15 | Employees may access only their own requests. | API and UI | Enforces separation between employees. |
| <a name="r16"></a>R16 | The API rejects a request if it contains no working days. | API and UI | Matches [Q13](#q13) and [D19](#d19). |
| <a name="r17"></a>R17 | Reject cross-calendar-year requests. Maintain one allocation per employee, leave type and year, without accrual or carry-over. | API, UI and DB (balance uniqueness) | Matches [Q14](#q14) and [D20](#d20). |
| <a name="r18"></a>R18 | All leave mutations shall acquire the same employee-level database row lock within a transaction before validating and updating requests or balances. | API and DB | [D21](#d21); prevents concurrent overlaps and overspending across leave types. |
| <a name="r19"></a>R19 | Each successful request mutation increments its version. A manager decision must include the reviewed version; a mismatch returns HTTP 409 without changing data. | API, UI and DB | [D22](#d22); prevents stale decisions. |
| <a name="r20"></a>R20 | Leave and holiday dates use date-only values; timestamps are stored in UTC. Past-date validation and displayed timestamps use the `Indian/Mauritius` time zone. | API, UI and DB | [D23](#d23); avoids time zone-dependent date errors. |
| <a name="r21"></a>R21 | Only a confirmed Pending-to-Approved or Pending-to-Rejected transition may trigger an email to the owner. | API after transaction disposal | Prevents notifications for refusals, rollbacks and cancellations ([D58](#d58)). |
| <a name="r22"></a>R22 | An email failure must not reverse the decision or change its successful API response. | Notification service | The employee's saved outcome remains authoritative ([K12](#k12)). |

### 3.5 Priorities

My first priority was to get one request all the way through the system. A successful submission alone would not tell me whether a manager could act on it or whether the employee could see the result after signing in again. I wanted both approval and rejection to work before adding balances or holiday calculations.

| Priority | Items |
|---|---|
| Must have | Both roles can sign in. Employees can submit a request, cancel it while pending and return to see the saved decision. Managers can approve or reject requests. The system records who decided and when, excludes weekends from the duration and starts locally with Docker. |
| Should have | Leave balance, then public-holiday exclusion, in that order of importance; manager history of decided requests; high-risk automated API tests and lightweight performance checks. Mandatory quality and manual QA requirements remain Must. |
| Could have | Half days and [local decision emails](#fr-13) were delivered. On 22 December I dropped [pending edits](#fr-11) from this assessment ([D63](#d63)). |
| Future ideas (not committed) | A manager views the leave history of a selected employee. Track separately in [section 8](#future-ideas). |

### 3.6 Risks

I used likelihood and impact to decide where to spend time first ([D32](#d32)). For example, a request could look correct on screen even if two managers were able to decide it at the same time. That risk calls for a test with competing decisions, not just a successful approval.

The ratings are estimates, not measured probabilities. The register separates possible failures from accepted limitations. [Section 10](#10-defects-fixes-and-retests) records defects that actually occurred. A passing test covers only the conditions tested.

| Risk and consequence | Likelihood / impact | Mitigation and verification | Remaining exposure |
|---|---|---|---|
| <a name="k1"></a>K1 - Running out of time could leave the core workflow or its verification incomplete. | High / High | Deliver Must-have requirements first; defer optional scope explicitly. See [priorities](#35-priorities). | Optional work remains deferred; see [current limitations](#known-limitations). |
| <a name="k2"></a>K2 - If Docker fails on a clean checkout, a reviewer cannot run the application. | Medium / High | Establish Compose early; repeat the clean-clone check ([QA26](#qa26)). The [candidate persistence check](#candidate-manual-qa--data-persistence) passed after both a restart and container recreation with the same volume ([QA9](#qa9)); volume loss and backup/restore were not tested. | A clean start on one machine does not guarantee the same result elsewhere. |
| <a name="k3"></a>K3 - An authentication or authorisation error could expose private leave details or allow an unauthorised decision. | Medium / High | Enforce backend role and ownership checks, secure cookies and CSRF protection; see [authentication sub-risks](#k3--authentication-and-authorization) and [NFR-04](#nfr-04). | Local exceptions and token expiry limits remain; see the individual risks below. |
| <a name="k4"></a>K4 - Concurrent requests could overlap or, once balances exist, spend the same allowance twice. | Medium / High | Use transactions and employee-level locks ([D21](#d21), [QA20](#qa20), [QA39](#qa39)). | The agent verified competing reservations and restorations in [balance QA](#leave-balance-verification). Direct database writes bypass the lock protocol. |
| <a name="k5"></a>K5 - A manager could decide a request after the employee has changed or cancelled it. | Medium / High | Require the reviewed version and return HTTP 409 on conflict ([D22](#d22), [QA24](#qa24), [QA29](#qa29)). | The cancellation race was tested, but the edit race was not. |
| <a name="k6"></a>K6 - An incorrect holiday list could cause the application to deduct too many or too few days. | Medium / Medium | Verify official holiday dates and test supported years and boundaries ([QA21](#qa21), [QA22](#qa22)). | The [source comparison and failure tests](#public-holiday-verification) passed. Future amendments and the [provisional date](#d53) still require review. |
| <a name="k7"></a>K7 - Incorrect annual allocations could give employees the wrong entitlement. | Medium / High | Verify the statutory source; document simplified eligibility and yearly allocation assumptions ([3.3](#33-assumptions), [QA38](#qa38)). | The figures were checked against a dated consolidation. Later changes and eligibility remain outside this check ([A1](#a1)). |
| <a name="k7-1"></a>K7.1 - Initialisation could omit or double-count existing consumption. | Medium / High | Under [K7](#k7), compare stored values with persisted active durations. The agent tested upgrades, conflicting records and repeated startup ([QA49](#qa49)). | A genuine excess or mismatch needs investigation and approval, not automatic repair ([D51](#d51), [D52](#d52)). |
| <a name="k7-2"></a>K7.2 - A request could use the wrong year or type. | Medium / High | Under [K7](#k7), use the original employee, leave type and requested year. The agent checked both years and types ([QA38](#qa38)). | Any later edit must transfer a reservation in the same transaction ([R11](#r11)). |
| <a name="k8"></a>K8 - Learning unfamiliar libraries could delay delivery. | Medium / Medium | Use familiar C# and React foundations; time-box learning and minimise dependencies ([D24](#d24), [D26](#d26)). | The builds passed ([QA41](#qa41)), but maintenance still requires familiarity with the stack. |
| <a name="k9"></a>K9 - Too little time for QA could leave defects undetected. | Medium / High | Test incrementally and reserve a final QA block; prioritise mandatory manual QA ([3.7](#37-verification-plan)). | The [final regression](#qa20-final) supplements but does not complete the [candidate checklist](#risk-review-and-release-gate). |
| <a name="k10"></a>K10 - Outdated documentation could mislead reviewers about setup or delivered features. | Medium / High | Keep requirement and QA IDs linked; review diagrams, shipped rules, evidence and setup before submission ([QA32](#qa32)). | Final reconciliation is outstanding. |
| <a name="k11"></a>K11 - If the candidate cannot explain AI-generated code, they may struggle to maintain it or change it during the interview. | Medium / High | Review generated changes, explain key flows and practise a small change; record AI contributions and checks ([section 12](#12-effort-and-ai-record)). | The contribution record is not evidence of candidate understanding. |
| <a name="k12"></a>K12 - A committed decision may lose its email if the process stops or SMTP fails. | Medium / Medium | Keep the dashboard authoritative, bound the attempt and record failures ([R22](#r22)). | [QA54](#qa54) verified failures. The [manager outage check](#q20-mail) confirmed the saved outcome. There is no durable recovery after interruption. |

<a name="k3--authentication-and-authorization"></a>

<a name="k3--authentication-and-authorisation"></a>

#### [K3](#k3) - Authentication and authorisation

These sub-risks cover [authentication (#8)](#issue-8-authentication-verification), [employee leave endpoints (#9)](#issue-9-employee-request-verification), [manager endpoints (#10)](#issue-10-manager-endpoint-verification) and [#12 evidence](#issue-12-frontend-authentication-verification). Ratings refer to the assessment environment. Role checks determine which actions an account may perform. Ownership checks restrict which records an employee can use. Ratings show likelihood first, then impact. These are possible failures, not [confirmed defects](#10-defects-fixes-and-retests).

| Risk (likelihood/impact) | Controls and remaining exposure | Evidence and related records |
|---|---|---|
| <a name="k3-1"></a>K3.1 (Low/High)<br>A self-issued token ties identity checks to this application rather than an independent provider. | Keep local assessment design; production should use OAuth/OIDC. Accepted assessment trade-off. | Accepted assessment trade-off.<br>[D11](#d11), [D17](#d17); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA10](#qa10), [QA28](#qa28) |
| <a name="k3-2"></a>K3.2 (Medium/High)<br>An insecure cookie could expose a session; requiring HTTPS locally could prevent sign-in. | Secure by default; explicit loopback-only HTTP exception. Local HTTP is not production-safe. | Verified: local HTTP and production-mode HTTPS integration.<br>[D47](#d47), [D49](#d49); [FR-01](#fr-01), [NFR-02](#nfr-02), [NFR-04](#nfr-04); [QA26](#qa26), [QA34](#qa34) |
| <a name="k3-3"></a>K3.3 (Medium/High)<br>Accepting bearer headers would introduce a second path for supplying credentials. | Read only the cookie; test header-only requests. No alternate credential transport. | Verified: cookie-only HTTP tests.<br>[D46](#d46), [D47](#d47); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA34](#qa34) |
| <a name="k3-4"></a>K3.4 (Medium/High)<br>A grace period could extend access after a token expires. | Enforce UTC expiry with no grace; test exact boundary. Hosts still need synchronised clocks. | Verified: before, at and after expiry.<br>[D16](#d16), [D47](#d47); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA10](#qa10), [QA34](#qa34) |
| <a name="k3-5"></a>K3.5 (Medium/High)<br>A forged request could change data. Checking the session first could also return the wrong error. | Check Origin/header before authentication; reject without mutation. This does not defend against trusted-origin XSS. | Verified: login/logout and test mutation.<br>[D46](#d46), [D48](#d48); [FR-01](#fr-01), [NFR-04](#nfr-04), [NFR-12](#nfr-12); [QA35](#qa35), [QA45](#qa45) |
| <a name="k3-6"></a>K3.6 (Low/High)<br>Someone with a copied token could continue to act after sign-out. | Delete the matching cookie and bound lifetime. Replay until expiry is accepted under [D16](#d16). | Verified deletion; accepted replay window.<br>[D16](#d16), [D47](#d47); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA34](#qa34) |
| <a name="k3-7"></a>K3.7 (Low/High)<br>A token could still grant a role that the account no longer holds. | Compare current-user role with database role on bootstrap. Other endpoints can still trust stale claims until expiry. | Verified bootstrap in [#8](https://github.com/aspyring/leave/issues/8); accepted stateless window. [#9](https://github.com/aspyring/leave/issues/9) rejects stale Employee claims on POST by checking the locked role; read-side window verified and retained. [#10](https://github.com/aspyring/leave/issues/10) rejects stale Manager claims on reads and decisions.<br>[D11](#d11), [D16](#d16), [D42](#d42); [FR-01](#fr-01), [NFR-04](#nfr-04); [QA4](#qa4), [QA34](#qa34) |
| <a name="k3-8"></a>K3.8 (Medium/Medium)<br>Another service on the same host could receive the cookie despite using a different port. | Use the same hostname and scheme, `/api` path and loopback-only bindings. Path and port do not isolate cookies. | Verified loopback and browser transport; shared host scope remains. The [candidate same-profile browser check](#candidate-manual-qa--multi-tab-authentication) passed ([QA48](#qa48)); this does not verify direct API authorisation or remove the cross-tab revalidation risk. The [role-switch retest](#b28) covers a missed sign-out, not instantaneous synchronisation.<br>[D46](#d46), [D47](#d47), [D49](#d49); [FR-01](#fr-01), [NFR-02](#nfr-02), [NFR-04](#nfr-04); [QA26](#qa26), [QA34](#qa34), [QA35](#qa35) |
| <a name="k3-9"></a>K3.9 (Medium/High)<br>Public demo passwords and repeated guesses could give others access to an account. | Local  users only; generic failures. Production must not reuse seeded demo accounts; throttling deferred. | Verified seeding and generic errors; throttling deferred.<br>[D17](#d17), [D49](#d49); [FR-01](#fr-01), [NFR-02](#nfr-02), [NFR-04](#nfr-04); [QA10](#qa10), [QA28](#qa28) |
| <a name="k3-10"></a>K3.10 (Medium/High)<br>An employee could read another employee’s leave details. | Apply the JWT subject predicate in every employee read; make missing and foreign IDs indistinguishable. Future endpoints must apply their own ownership checks. | Implemented and verified by isolated API/DB tests and direct API calls.<br>[D11](#d11), [D37](#d37), [D42](#d42), [D45](#d45); [FR-03](#fr-03), [NFR-04](#nfr-04), [R15](#r15); [QA5](#qa5) |
| <a name="k3-11"></a>K3.11 (Medium/High)<br>A client could supply fields such as the owner or status and override a business rule. | Reject unmapped submission properties; construct the entity from the verified subject and server values. Future DTO changes need the same checks. | Implemented and verified by overposting tests and saved-row comparison.<br>[D26](#d26), [D42](#d42), [D43](#d43); [FR-02](#fr-02), [NFR-04](#nfr-04), [NFR-07](#nfr-07); [R8](#r8), [R19](#r19); [QA1](#qa1), [QA7](#qa7), [QA45](#qa45) |
| <a name="k3-12"></a>K3.12 (Low/High)<br>An incorrect recipient or exposed inbox could disclose leave details. | Read the owner from the committed request, encode message content and restrict the shared viewer to local synthetic use. | [QA50](#qa50), [QA51](#qa51) and [QA55](#qa55) verified addressing and capture. The viewer does not isolate employees. |

Related delivery controls: [K1](#k1) limits [#8](https://github.com/aspyring/leave/issues/8) to backend authentication; [K2](#k2) covers reviewer key setup and Compose startup; [K8](#k8) favours framework primitives; [K9](#k9) pairs changes with incremental tests; [K10](#k10) reconciles contracts and evidence here; [K11](#k11) records AI contributions and interview rationale.

**[#12](https://github.com/aspyring/leave/issues/12) risk review:** [K3](#k3) was mitigated for the tested sign-in interface but remains open. See [#12 evidence](#issue-12-frontend-authentication-verification) for cookie lifecycle ([K3.2](#k3-2), [K3.3](#k3-3), [K3.4](#k3-4), [K3.6](#k3-6), [K3.7](#k3-7), [K3.8](#k3-8)), exact-origin CORS/CSRF ([K3.5](#k3-5), [K3.8](#k3-8)) and generic failures ([K3.9](#k3-9)). Browser role checks support [R1](#r1) and [R8](#r8); API policies and [R15](#r15) ownership remain authoritative. The checks did not change the risks from token reuse, a shared host, cross-site scripting (XSS) or outdated role claims.

[K10](#k10) was mitigated for this increment by reconciling setup, [F1](#f1), [F7](#f7) and evidence; final documentation and full workflow QA remain open.

**[#13](https://github.com/aspyring/leave/issues/13) risk review** ([#13 evidence](#issue-13-employee-frontend-verification)): [K3](#k3) ([K3.4](#k3-4), [K3.5](#k3-5), [K3.8](#k3-8), [K3.10](#k3-10), [K3.11](#k3-11)) - role guard, identity-keyed views, aborted stale reads, immediate reauthentication on 401 and a three-field POST support server authorisation. Cookies remain shared across ports; use separate profiles. Already rendered data can lag another tab’s session change until revalidation.

[K4.1](#k4-1) - disable duplicate submits and never replay an ambiguous write automatically. A refresh can race a still-running transaction; a repeated submission is not guaranteed to have the same effect as one submission.

[K6.1](#k6-1) - compare calendar dates with today in Mauritius and display saved days, not an estimate; device-clock drift remains possible.

[K9](#k9) - sampled keyboard and width checks are not a full accessibility audit.

[K1](#k1), [K10](#k10), [K11](#k11) - keep adjacent work separate, record actual browser coverage and retain candidate review.

**[#14](https://github.com/aspyring/leave/issues/14) risk review** ([#14 evidence](#issue-14-manager-frontend-verification)): [K3](#k3) ([K3.4](#k3-4), [K3.5](#k3-5), [K3.7](#k3-7), [K3.8](#k3-8), [K3.10](#k3-10), [K3.11](#k3-11)) - the existing role guard and identity-keyed layout isolate the queue. Reads are cancelled on view changes; POSTs carry the reviewed version and only a rejection adds a reason. The API still enforces access. Shared-host cookies, cross-tab revalidation delay and the [accepted replay window](#k3-6) remain.

[K5](#k5) and [K4.1](#k4-1) - a confirmed decision uses the opened detail, not the list or a later refetch. The dialog blocks repeat actions during the write. A conflict or uncertain outcome discards confirmation and reloads the queue; another POST requires fresh detail and explicit confirmation. A read may race a late commit; the server lock and version check, not the disabled button, prevent two decisions.

[K6.1](#k6-1) - render persisted days and ISO dates, with Mauritius timestamps.

[K9](#k9) - the keyboard and contrast samples do not constitute an accessibility audit.

[K1](#k1), [K10](#k10), [K11](#k11) - keep history and balance work separate, retain evidence and require candidate review.

**[#15](https://github.com/aspyring/leave/issues/15) risk review** ([evidence](#issue-15-cancellation-verification)).

[K3](#k3), [K3.10](#k3-10), [K3.11](#k3-11): policy, CSRF, owner predicate and strict DTO prevent cross-employee writes and client-selected business fields. Existing cookie and role-drift limitations remain.

[K4](#k4), [K4.1](#k4-1): all writers lock the same employee first; a waiting submission sees a committed cancellation, but a submission checked first still conflicts. The three-second command timeout remains; direct SQL can bypass this protocol.

[K5](#k5): stale managers cannot overwrite cancellation, or vice versa. An uncertain POST may commit after a recovery read, so even a freshly displayed Pending action still requires confirmation and a server-side version check.

#### Issue [#9](https://github.com/aspyring/leave/issues/9) transaction and date sub-risks

| Risk (likelihood/impact) | Controls and remaining exposure | Verification |
|---|---|---|
| <a name="k4-1"></a>K4.1 (Medium/High)<br>A lock timeout or failed write could interrupt a change and leave data inconsistent (under [K4](#k4)) | Keep transactions short and retain the three-second command timeout. Roll back on failure, distinguish conflicts from infrastructure errors and avoid blind retries. Sustained contention can still return 500. Direct DB writes or a future writer skipping the shared employee lock can bypass overlap protection. | Implemented and verified: coordinated lock wait, timeout, injected write failure and subsequent successful requests.<br>[D21](#d21), [D29](#d29), [D33](#d33); [NFR-05](#nfr-05), [NFR-12](#nfr-12); [R5](#r5), [R18](#r18); [QA33](#qa33), [QA39](#qa39), [QA45](#qa45) |
| <a name="k6-1"></a>K6.1 (Medium/High)<br>An incorrect weekday or business date could change the duration or reject a valid start date (related to [K6](#k6); holiday risk unchanged) | Use a pure working-day calculator, derive the Mauritius business date from a replaceable clock and reject dates that map to infinity. The app still depends on time zone data; the [holiday tests](#public-holiday-verification) cover coincident dates, weekend exclusions and browser consistency. | Implemented and verified: weekday, boundary, controlled-clock and persisted-date tests.<br>[D19](#d19), [D20](#d20), [D23](#d23), [D43](#d43); [FR-07](#fr-07), [NFR-07](#nfr-07); [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20); [QA16](#qa16), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |

For [#9](https://github.com/aspyring/leave/issues/9), [K1](#k1) tracks scope pressure from neighbouring issues (see the [#18](https://github.com/aspyring/leave/issues/18) clarification below). [K10](#k10) covers drift between the tracker, this README and local guidance: the repository-level instruction/context files were absent, so the available global instructions, historical context and approved design informed delivery. No historically removed files were restored. The parent risks and ratings did not change during that work; [K5](#k5) was unverified at the end of [#9](https://github.com/aspyring/leave/issues/9).

**[#10](https://github.com/aspyring/leave/issues/10) risk review** ([evidence](#issue-10-manager-endpoint-verification)): [K3.3](#k3-3)–[K3.5](#k3-5), [K3.7](#k3-7) and [K3.10](#k3-10)–[K3.11](#k3-11) were checked on manager routes ([FR-01](#fr-01), [FR-03](#fr-03), [FR-04](#fr-04), [NFR-04](#nfr-04), [D42](#d42), [D46](#d46)–[D49](#d49), [R1](#r1), [R15](#r15), [QA4](#qa4), [QA5](#qa5), [QA34](#qa34), [QA35](#qa35)).

[K4](#k4) and [K4.1](#k4-1): decisions and submissions queued on the same employee; timeout and injected failure left the original row intact ([R5](#r5), [R18](#r18), [D21](#d21), [QA17](#qa17), [QA39](#qa39), [QA45](#qa45)).

[K5](#k5): a stale Pending version and competing decisions returned 409 without overwriting the winner ([FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05), [D22](#d22), [R19](#r19), [QA8](#qa8), [QA24](#qa24), [QA29](#qa29)). UI recovery and balance checks are not verified.

[K1](#k1), [K9](#k9), [K10](#k10), [K11](#k11): keep history and balances out of [#10](https://github.com/aspyring/leave/issues/10), separate direct API evidence from browser QA, document the [#16](https://github.com/aspyring/leave/issues/16) boundary and review the [decision service](./backend/Leave/LeaveRequestService.cs) against [F3](#f3). Candidate review and final handover remain open ([QA31](#qa31), [QA32](#qa32), [QA42](#qa42)).

### 3.7 Verification plan

I planned to check each change in the browser, through the API and against the stored records. A success message alone would not tell me whether the right employee, duration or decision had been saved. The plan calls for dummy data, a record of the revision and environment, and a final regression of the delivered workflow.

Manual QA is mandatory. Automated API tests are a Should-have and supplement the manual checks ([D33](#d33), [D34](#d34)). The [QA record](#9-qa-record) distinguishes the checks I performed from those the agent ran.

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
| API | Exercise valid and invalid calls, authorisation, ownership, validation, terminal transitions and competing operations directly. Use separate cookie jars per role and the required Origin/custom header on unsafe requests; check CORS and CSRF ([QA34](#qa34), [QA35](#qa35)). | Postman, curl or VS Code REST Client |
| Database | Inspect stored requests, decision metadata, any implemented allocations and persistence after a non-destructive restart. | PostgreSQL `psql` |
| Diagnostics and performance | Inspect safe correlated logs; if performance testing is delivered, run the agreed local workload. | Docker Compose logs; k6 and browser developer tools (proposed) |

Record scenario/preconditions, steps/test data, expected and actual results, Pass/Fail/Not tested and evidence in [section 9](#9-qa-record). Use screenshots, sanitised API responses, database observations or reproducible commands; never capture credentials, tokens or real personal data. Document defects, fixes and observed retests in [section 10](#10-defects-fixes-and-retests). Reserve time for final regression, a clean checkout ([QA26](#qa26)) and the handover review ([QA32](#qa32)). Keep mandatory checks ahead of optional work.

#### Definition of Done

Task-level criteria ([D35](#d35)): complete each applicable check before moving an issue to Done. For a documentation-only task, code and runtime checks may be inapplicable; explain any omitted checks in the issue.

- [ ] Acceptance criteria are satisfied, with relevant FR/NFR and QA IDs referenced.
- [ ] Code is reviewed and understood; relevant tests are executed and observed results recorded.
- [ ] Authorisation and validation are checked where applicable.
- [ ] Documentation and diagrams are updated where affected.
- [ ] Changes are committed with a meaningful message; issue and project status are updated.

These are a reusable task template, not the status of a particular issue. The assessment-level checks are in [submission readiness](#submission-readiness).

### 3.8 Changes to the plan

| Date | What changed | Why |
|---|---|---|
| 2026-12-17 | Confirmed frontend choices ([D12](#d12)–[D14](#d14)). | Completed the first planning round. |
| 2026-12-17 | Confirmed authentication choices ([D15](#d15)–[D17](#d17)). | Completed the second planning round. |
| 2026-12-17 | Confirmed holiday coverage, zero-working-day validation and yearly allocations ([D18](#d18)–[D20](#d20)). | Resolved business-rule edge cases during planning round 3. |
| 2026-12-17 | Confirmed concurrency and date/time conventions ([D21](#d21)–[D23](#d23)). | Resolved risks to data integrity during planning round 4. |
| 2026-12-17 | Confirmed supported technology versions, strict TypeScript and simple layered backend architecture ([D24](#d24)–[D26](#d26)). | Reduce setup uncertainty and keep the implementation maintainable. |
| 2026-12-17 | Confirmed measurable performance goals, accessibility criteria and error handling/logging ([D27](#d27)–[D29](#d29)). | Make quality expectations verifiable without expanding the core workflow. |
| 2026-12-17 | Confirmed role-specific dashboards, feedback and risk-driven delivery ([D30](#d30)–[D32](#d32)); recorded employee-specific manager history as a future idea. | Complete the planned journey and manage delivery risk without expanding scope. |
| 2026-12-17 | Confirmed automated and manual verification, completion criteria and a flexible 24-hour budget ([D33](#d33)–[D36](#d36)). | Conclude written planning with a risk-based QA strategy and protect mandatory delivery and evidence time. |
| 2026-12-17 | Removed the standalone state diagram from the design deliverables ([#4](https://github.com/aspyring/leave/issues/4#event-39762720395)); began the [use case model](#131-use-case-diagram). | Candidate requested a smaller diagram set. Lifecycle rules and QA remain unchanged. |
| 2026-12-17 | Clarified the [use case actors](#131-use-case-diagram): Guest signs in; authenticated Employee and Manager sign out and access their permitted workflows. | Make the unauthenticated entry point explicit without adding a database role or changing the agreed scope. |
| 2026-12-17 | Began the [ER model](#132-entity-relationship-diagram) after the use case review. | Derive the proposed schema from the agreed requirements before implementation. |
| 2026-12-17 | Confirmed ER design choices [D37](#d37)–[D41](#d41); drafted the [class diagram](#133-class-diagram). | Resolve schema choices and translate the approved ER model into backend responsibilities before implementation. Class design was pending review at this point. |
| 2026-12-18 | Confirmed class design choices [D42](#d42)–[D45](#d45); drafted the [data flow diagram](#134-data-flow-diagram). | Fix backend responsibility boundaries and review authentication transport before implementation. Data flow diagram (DFD) transport choices remained proposed at this point. |
| 2026-12-18 | Confirmed direct browser-to-API transport, API-owned JWT cookie, CSRF checks and loopback port exposure ([D46](#d46)–[D49](#d49)); concluded system design. | Preserve separate frontend and backend without a forwarding layer; keep PostgreSQL private and make direct API QA reproducible. |
| 2026-12-18 | Clarified [#10](#manager-requests-api) and [#16](https://github.com/aspyring/leave/issues/16) delivery order without changing [D1](#d1)–[D49](#d49). | Persist mandatory decision fields now; verify the deciding manager and time on the outcome view separately. Pending detail does not introduce [FR-10](#fr-10) history. |
| 2026-12-19 | The candidate approved [#17](https://github.com/aspyring/leave/issues/17) with fixed years and explicit reconciliation rules ([D50](#d50), [D51](#d51), [D52](#d52)). | Initialisation and all request writers changed together so that no newly initialised balance could be bypassed by an old workflow. |
| 2026-12-21 | The candidate checked the notices and approved [#43](https://github.com/aspyring/leave/issues/43), including [D53](#d53)–[D56](#d56). | The [implementation and checks](#public-holiday-verification) keep historical charges separate from new calculations. |
| 2026-12-21 | The candidate approved [#39](https://github.com/aspyring/leave/issues/39) after [#43](https://github.com/aspyring/leave/issues/43), ahead of editing. | [Half days](#half-day-verification) reuse existing periods, balances and calendar checks. Editing remains separate under [FR-11](#fr-11). |
| 2026-12-21 | The candidate promoted [IDEA-01](#idea-01) to [FR-13](#fr-13) and approved implementing [#26](https://github.com/aspyring/leave/issues/26) before [#19](https://github.com/aspyring/leave/issues/19). | The notification trigger uses the existing manager workflow. The original feedback and keyboard acceptance criteria remain open for frontend refinement; focused decision checks do not close that issue. |
| 2026-12-21 | The candidate approved [#47](https://github.com/aspyring/leave/issues/47) before [#19](https://github.com/aspyring/leave/issues/19). | Replace the temporary receipt with [shared history](#d60). The wider interface review remains open. |
| 2026-12-22 | I approved [#19](https://github.com/aspyring/leave/issues/19), including the Zinc and Indigo redesign, three theme preferences and employee status filtering. I dropped [FR-11](#fr-11). | Prioritise clarity, keyboard access and regression evidence over editing. See [D61](#d61), [D62](#d62) and [D63](#d63). |

### 3.9 Requirements

These requirements define the planned scope, not completed functionality. The assessment brief is the source of mandatory delivery constraints; the [open questions](#32-open-questions-and-my-answers), [assumptions](#33-assumptions), [proposed rules](#34-proposed-rules) and [decision log](#4-decision-log) define the candidate's product choices. See [3.5 Priorities](#35-priorities) for the delivery order.

**Priority:** Must = essential; Should = deliver after the essential workflow; Could = first to defer if time is limited. Numbers in parentheses preserve the agreed order for balance, holidays, editing and half days. Requirements for deferred features apply only if those features are delivered. Every requirement has planned acceptance checks and links to the [QA record](#9-qa-record); a link is not evidence of a passing test.

#### Functional requirements

| Requirement and priority | Expected behaviour and acceptance criteria | Source and verification |
|---|---|---|
| <a name="fr-01"></a>FR-01<br>Must | The system shall allow unauthenticated users to access sign-in and authenticate seeded employees and managers before granting access to protected workflows. Authenticated users shall be able to sign out.<br>**Acceptance:** A guest can access login without a session; a valid login per role grants the correct dashboard; invalid credentials leave the user unauthenticated; anonymous access to protected workflows is rejected; logout and expiry return the browser to login. | Brief §5; [D11](#d11)<br>**Checks:** [QA6](#qa6), [QA10](#qa10), [QA34](#qa34), [QA48](#qa48) |
| <a name="fr-02"></a>FR-02<br>Must | The system shall allow an employee to submit a leave request for one leave type and a valid date range, initially in Pending status.<br>**Acceptance:** A valid submission is stored and displayed; a manager cannot submit. | Brief §1, §5; [R3](#r3), [R8](#r8)<br>**Checks:** [QA1](#qa1), [QA7](#qa7), [QA11](#qa11) |
| <a name="fr-03"></a>FR-03<br>Must | The system shall allow employees to view only their own requests and saved outcomes.<br>**Acceptance:** After signing in again, the owner sees the decision; another employee cannot retrieve the request. | Brief §1, §5; [R15](#r15)<br>**Checks:** [QA2](#qa2), [QA3](#qa3), [QA5](#qa5) |
| <a name="fr-04"></a>FR-04<br>Must | The system shall allow managers to view the shared pending queue and approve or reject pending requests.<br>**Acceptance:** A manager can decide requests from either employee; employees cannot decide; repeat decisions are blocked. | Brief §1; [R1](#r1); [A2](#a2)<br>**Checks:** [QA2](#qa2), [QA3](#qa3), [QA4](#qa4), [QA8](#qa8), [QA12](#qa12) |
| <a name="fr-05"></a>FR-05<br>Must | The system shall require a non-blank rejection reason and persist the deciding manager and timestamp for every decision.<br>**Acceptance:** Blank rejection is blocked; the reason and decision metadata persist. | [R2](#r2), [R14](#r14)<br>**Checks:** [QA3](#qa3), [QA13](#qa13), [QA14](#qa14) |
| <a name="fr-06"></a>FR-06<br>Must | The system shall allow an employee to cancel only their own pending request.<br>**Acceptance:** Cancellation succeeds for the owner while pending; other users and terminal requests are blocked. | [Q1](#q1); [R13](#r13)<br>**Checks:** [QA15](#qa15) |
| <a name="fr-07"></a>FR-07<br>Must | The system shall reject invalid ranges, starts before today in Mauritius, ranges spanning calendar years and ranges with no working days. It shall exclude weekends from the count and reject overlaps with the same employee’s pending or approved requests.<br>**Acceptance:** Invalid dates, active overlaps, zero-working-day and cross-year requests are rejected; a Friday–Monday range counts as two days when neither is a holiday. | [Q2](#q2), [Q3](#q3); [R5](#r5), [R6](#r6), [R16](#r16), [R17](#r17); [D19](#d19) and [D20](#d20); [D23](#d23)<br>**Checks:** [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| <a name="fr-08"></a>FR-08<br>Should (1) | The system shall maintain separate annual and sick leave balances for each employee and calendar year, without accrual or carry-over. Submission reserves days. Approval keeps the reservation; rejection or cancellation restores it.<br>**Acceptance:** Each supported year has independent seeded balances of 22 and 15 days respectively (subject to [A1](#a1) verification); insufficient balance is rejected; restoration occurs exactly once. | [Q5](#q5); [R3](#r3), [R4](#r4), [R7](#r7); [A1](#a1); [D5](#d5), [D20](#d20); [R17](#r17)<br>**Checks:** [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) |
| <a name="fr-09"></a>FR-09<br>Should (2) | The system shall exclude seeded Mauritian public holidays and reject date ranges outside 2026 and 2027.<br>**Acceptance:** A seeded weekday holiday in each supported year is excluded; an unsupported year is rejected clearly. | [R6](#r6), [R9](#r9); [A3](#a3); [D4](#d4), [D6](#d6), [D18](#d18)<br>**Checks:** [QA21](#qa21), [QA22](#qa22) |
| <a name="fr-10"></a>FR-10<br>Should | The system shall allow managers to view approved and rejected request history.<br>**Acceptance:** Decided requests leave the pending queue and appear in history. | [Q12](#q12); [R12](#r12)<br>**Checks:** [QA12](#qa12); [#47](https://github.com/aspyring/leave/issues/47) [history verification](#manager-history-verification) |
| <a name="fr-11"></a>FR-11<br>Could (3) | The system shall allow employees to edit their own pending requests, revalidate the changes and adjust any existing reservation.<br>**Acceptance:** Valid edits persist; invalid edits leave the request and balance unchanged; other owners and terminal requests are blocked. | [Q11](#q11); [R11](#r11); [D9](#d9)<br>**Checks:** [QA23](#qa23), [QA24](#qa24) |
| <a name="fr-12"></a>FR-12<br>Could (4) | The system shall support single-day morning or afternoon leave in 0.5-day increments.<br>**Acceptance:** Opposite halves may coexist; matching halves or a full day overlap; half-day multi-date or non-working-day requests are rejected. | [Q7](#q7), [Q10](#q10); [R10](#r10); [D7](#d7), [D8](#d8)<br>**Checks:** [QA25](#qa25) |
| <a name="fr-13"></a>FR-13<br>Could (5) | After a manager decision, notify the owning employee by email.<br>**Acceptance:** With local capture available, Mailpit shows the correct recipient, saved decision, duration, period, manager, Mauritius time, balance effect, dashboard link and rejection reason only where applicable. | [IDEA-01](#idea-01); [R21](#r21), [R22](#r22); [D57](#d57)–[D59](#d59)<br>**Checks:** [QA50](#qa50)–[QA55](#qa55) |

#### Non-functional requirements

| Requirement and priority | Expected behaviour and acceptance criteria | Source and verification |
|---|---|---|
| <a name="nfr-01"></a>NFR-01<br>Must | The application shall use separate Next.js frontend and ASP.NET Core API services with PostgreSQL as the durable data store; backend controllers, services and EF Core shall have separate responsibilities. The browser shall call ASP.NET Core directly, with no Next.js forwarding or business logic.<br>**Acceptance:** A complete browser-to-API-to-database workflow is verified. The code review confirms the agreed layer boundaries. | Brief §4; [D1](#d1); [D26](#d26); [D42](#d42)–[D45](#d45); [D46](#d46)<br>**Checks:** [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA9](#qa9), [QA42](#qa42) |
| <a name="nfr-02"></a>NFR-02<br>Must | The repository shall provide separate Dockerfiles, root compose.yaml, example configuration, migrations and repeatable dummy seed data for at least two employees and one manager; compatible versions shall be pinned and strict TypeScript enabled. Frontend and API host ports shall be loopback-only; PostgreSQL shall have no published host port.<br>**Acceptance:** A clean clone starts using the documented commands; restart/reseed does not duplicate users or reset existing data; dependency and type checks pass. | Brief §4, §10; [D24](#d24), [D25](#d25), [D49](#d49)<br>**Checks:** [QA26](#qa26), [QA27](#qa27), [QA41](#qa41) |
| <a name="nfr-03"></a>NFR-03<br>Must | Normal container restarts shall preserve users, requests, decisions and any implemented balances.<br>**Acceptance:** Restart without removing volumes and compare stored records. | Brief §4; [R14](#r14)<br>**Checks:** [QA9](#qa9): [agent regression](#mandatory-mvp-regression) and [candidate persistence check](#candidate-manual-qa--data-persistence) |
| <a name="nfr-04"></a>NFR-04<br>Must | The API shall enforce authentication, role and ownership checks independently of the UI; credentials and secrets shall be protected. JWTs shall not be exposed to browser JavaScript; ASP.NET Core shall manage the JWT cookie, restrict credentialed CORS to the exact configured frontend origin, and reject unsafe requests without the exact trusted Origin and required custom header (including sign-in and sign-out).<br>**Acceptance:** Anonymous and invalid/expired-token calls to protected resources, wrong-role calls and cross-owner calls fail; sign-in remains accessible to guests. Inspect password hashing, cookie flags, CORS, CSRF rejection without mutation, and repository configuration. | Brief §5; [R1](#r1), [R8](#r8), [R15](#r15); [D11](#d11); [D46](#d46)–[D49](#d49)<br>**Checks:** [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA10](#qa10), [QA11](#qa11), [QA15](#qa15), [QA28](#qa28), [QA34](#qa34), [QA35](#qa35); [QA48](#qa48) (browser UI only) |
| <a name="nfr-05"></a>NFR-05<br>Must | The API shall enforce validation and atomic state transitions using employee-level row locks and request version checks, preventing conflicting or repeated decisions and, when balances are implemented, overspending or duplicate restoration.<br>**Acceptance:** Concurrent decisions or submissions cannot corrupt state or create active overlaps; stale decisions return HTTP 409; failed updates do not change persisted data. | Brief §6; [D21](#d21), [D22](#d22)<br>**Checks:** [QA8](#qa8), [QA20](#qa20), [QA24](#qa24), [QA29](#qa29), [QA39](#qa39) |
| <a name="nfr-06"></a>NFR-06<br>Must | The interface shall be desktop-first and responsive across desktop and tablet widths, with selected WCAG 2.2 AA accessibility criteria, role-specific dashboards with a shared layout, inline validation, success toasts, persistent errors, confirmation dialogs for terminal actions and loading/empty states.<br>**Acceptance:** Both roles can navigate by keyboard; focus is visible, labels are associated with inputs, contrast meets applicable AA criteria, statuses are not colour-only, errors identify fields, and dialogs manage focus. Check desktop and tablet layouts, role-specific navigation, safe retry, disabled duplicate-submit controls during mutations and conflict/session-expiry recovery. Full WCAG compliance is not claimed. | Brief §6; [D28](#d28), [D30](#d30), [D31](#d31)<br>**Checks:** [QA30](#qa30), [QA44](#qa44), [QA46](#qa46), [QA47](#qa47) |
| <a name="nfr-07"></a>NFR-07<br>Must | UI, API and database behaviour shall remain consistent, with the API authoritative for access, validation, day counts and saved outcomes; use date-only leave dates and UTC timestamps displayed in Mauritius time.<br>**Acceptance:** Compare displayed values and statuses with API responses and persisted records. | Brief §6, §8; [D23](#d23)<br>**Checks:** [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA7](#qa7), [QA18](#qa18), [QA40](#qa40) |
| <a name="nfr-08"></a>NFR-08<br>Must | The delivery shall be traceable through risk-driven ordered tasks, dated progress evidence, incremental commits and at least one reviewed and merged pull request.<br>**Acceptance:** Inspect the linked board, initial and progress evidence, commit history, PR validation, task completion evidence, and evidence that future ideas and deferred scope are tracked separately. | Brief §7, §10; [D32](#d32), [D35](#d35)<br>**Checks:** [QA31](#qa31) |
| <a name="nfr-09"></a>NFR-09<br>Must | The root README shall document setup, decisions, executed manual QA, defects, retests, limitations, effort and AI contributions, and link supporting evidence.<br>**Acceptance:** Review the README and evidence against the submission readiness checklist; verify setup from a clean clone, record incremental and final manual QA, and distinguish actual effort from the planning budget and untested work. | Brief §8, §10; [D34](#d34), [D35](#d35), [D36](#d36)<br>**Checks:** [QA26](#qa26), [QA32](#qa32) |
| <a name="nfr-10"></a>NFR-10<br>Should | High-risk API rules should have repeatable integration tests using xUnit, WebApplicationFactory and real PostgreSQL Testcontainers; frontend QA remains manual.<br>**Acceptance:** Run the documented test command against isolated PostgreSQL fixtures; record observed results and disclose omitted coverage. See [automated API integration tests](#automated-api-integration-tests). | [D10](#d10), [D33](#d33); Brief §9<br>**Checks:** [QA33](#qa33) |
| <a name="nfr-11"></a>NFR-11<br>Should | The application should respond promptly under lightweight local load.<br>**Acceptance:** After startup, with 1,000 leave requests and 10 concurrent authenticated users, target API p95 at or below 500 ms, typical page loading within 2 seconds and no unexpected server errors. Record machine, workload and measurement method. | [D27](#d27)<br>**Checks:** [QA43](#qa43) |
| <a name="nfr-12"></a>NFR-12<br>Must | The API shall use centralised exception handling, consistent ProblemDetails responses and structured ILogger console logging with request correlation identifiers; the UI shall show actionable errors without exposing stack traces.<br>**Acceptance:** Verify expected HTTP statuses and inspect Docker logs for startup, migration/seed failure, authentication failure, submission, decision, conflict and unexpected exception events; no passwords, JWTs or sensitive leave reasons appear in logs. | [D29](#d29)<br>**Checks:** [QA45](#qa45) |

#### Scope boundaries and open decisions

- Employee-specific manager leave history remains a [future idea](#idea-02). [Decision email](#fr-13) is local capture only. General manager decision history implements [FR-10](#fr-10) (Should). Deployment, a separate mobile experience and a custom design system are not required by the brief.
- The [assessment allocations](#a1) have a dated statutory reference. The [calendar](#mauritius-public-holidays) records dated notices and the outstanding moon-sighting qualification ([A3](#a3)).
- Supported major versions are confirmed in [D24](#d24); the plan required compatible patch versions and Docker image tags to be verified and pinned during initialisation (see [QA41](#qa41)). Concurrency and date/time conventions are confirmed in [D21](#d21), [D22](#d22) and [D23](#d23). Zero-working-day and cross-year requests are rejected ([D19](#d19)–[D20](#d20)). Allocations and holiday coverage both apply to 2026 and 2027.
- **Allocation coverage:** Only years with seeded allocations have a balance available (2026 and 2027 only, under [D50](#d50)); requests without an allocation must not be silently accepted or invent an allocation. Existing feature priorities remain unchanged.
- Exact test dependency versions, test commands and performance measurement workload/tools must be verified during implementation and QA. Automated API testing is Should-have; manual QA is mandatory.
- Local performance targets are confirmed as Should-have in [NFR-11](#nfr-11); they are not a production service-level agreement. No availability percentage is specified.
- If a feature is deferred, update the [plan changes](#38-changes-to-the-plan), [decision log](#4-decision-log), [shipped rules](#7-rules-and-assumptions) and [status and limitations](#11-status-and-limitations). Do not mark its QA as passed.

---

**Issue [#9](https://github.com/aspyring/leave/issues/9) scope clarification (2026-12-18):** [#9](https://github.com/aspyring/leave/issues/9) implements authoritative backend weekday counts ([FR-07](#fr-07), [R6](#r6)), because the request is stored with its duration. [#18](https://github.com/aspyring/leave/issues/18) retains frontend calculation, API/UI consistency and full [QA18](#qa18). No change to [D1](#d1)–[D49](#d49), issue state or feature priorities.

## 4. Decision log

These are the choices I made or confirmed during planning and design. The dates show when I made each decision, not when the feature became available. The verification column links to the planned checks. For what actually ran, see [the regression results](#mandatory-mvp-regression) and [balance verification](#leave-balance-verification).

| Decision and date | Choice and rationale | Alternative considered and effect of the choice | Verification |
|---|---|---|---|
| <a name="d1"></a>D1<br>2026-12-17 | Use ASP.NET Core (C#) for the backend and Next.js with React for the frontend.<br>**Why:** I already work with C# and React. I wanted to be able to explain and change the code during the interview rather than spend part of the seven days learning Django. | **Alternative:** Django (Python) for the backend; Vite + React for the frontend.<br>**Effect:** The choice affects delivery speed and reliability rather than user behaviour. | Verify Docker Compose startup from a clean checkout ([QA26](#qa26)); not yet executed when this decision was recorded. See [later evidence](#clean-checkout-verification) |
| <a name="d2"></a>D2<br>2026-12-17 | Support annual and sick leave. The proposed allocations of 22 and 15 days respectively are provisionally based on the Workers’ Rights Act 2019 as amended.<br>**Why:** The proposed figures reflect a Mauritian workplace, but the primary source still needs checking ([A1](#a1)). | **Alternative:** One generic leave type; invented amounts.<br>**Effect:** If balances are delivered, employees will see a separate balance for each type. | See [section 9](#9-qa-record): [QA19](#qa19), [QA38](#qa38) |
| <a name="d3"></a>D3<br>2026-12-17 | Any manager can decide any pending request.<br>**Why:** A shared queue lets a manager pick up any pending request without needing a reporting structure. | **Alternative:** Only the employee's assigned manager decides.<br>**Effect:** Managers see every pending request. | Verify access rules in [QA4](#qa4) and [QA12](#qa12) |
| <a name="d4"></a>D4<br>2026-12-17 | Exclude weekends and Mauritian public holidays from the day count.<br>**Why:** Only working days missed should count as leave. | **Alternative:** Weekends only.<br>**Effect:** Excluding holidays requires a seeded list and reduces the count when a holiday falls on a weekday. | See [section 9](#9-qa-record): [QA18](#qa18), [QA21](#qa21) |
| <a name="d5"></a>D5<br>2026-12-17 | Reserve days on submission and restore them on rejection or cancellation.<br>**Why:** If someone has three days left, two pending requests for two days each should not both be accepted. Waiting until approval would leave the same days available twice. | **Alternative:** Deduct only when approved.<br>**Effect:** The available balance would fall on submission rather than approval. | See [section 9](#9-qa-record): [QA19](#qa19), [QA20](#qa20) |
| <a name="d6"></a>D6<br>2026-12-17 | Only accept dates inside the years that have seeded public holidays.<br>**Why:** Rejecting unsupported years avoids silently counting holidays as working days. | **Alternative:** Count weekends only outside those years.<br>**Effect:** A request far in the future is rejected with a clear message. | See [section 9](#9-qa-record): [QA22](#qa22) |
| <a name="d7"></a>D7<br>2026-12-17 | Half days are supported (0.5 of a working day).<br>**Why:** Half days reflect how employees take leave. | **Alternative:** Full days only.<br>**Effect:** Balances move in half-day steps; overlap checks work at half-day level. | See [section 9](#9-qa-record): [QA25](#qa25) |
| <a name="d8"></a>D8<br>2026-12-17 | Allow a half day only for a single date, either morning or afternoon.<br>**Why:** Restricting half days to a single date simplifies counting and overlap checks. | **Alternative:** Half days at the start or end of a multi-day range.<br>**Effect:** A multi-day request always covers whole days. | See [section 9](#9-qa-record): [QA25](#qa25) |
| <a name="d9"></a>D9<br>2026-12-17 | Employees can edit a request while it is pending.<br>**Why:** Employees can correct a mistake in one step. | **Alternative:** Cancel and resubmit only.<br>**Effect:** Edits are re-validated and the reserved balance is adjusted. | See [section 9](#9-qa-record): [QA23](#qa23), [QA24](#qa24) |
| <a name="d10"></a>D10<br>2026-12-17 | Combine manual QA with a small set of automated API tests.<br>**Why:** I wanted to check the journey as a user would see it and have a quick way to repeat the riskier API checks after a change. | **Alternative:** Manual QA only.<br>**Effect:** Users benefit indirectly from more reliable workflows. | See [section 9](#9-qa-record): [QA33](#qa33) |
| <a name="d11"></a>D11<br>2026-12-17 | Use API-issued JWTs for sign-in. [D47](#d47) specifies how the cookie carries the token.<br>**Why:** The API can verify each request without storing a server session, which also simplifies direct testing. | **Alternative:** Traditional cookie-based server session.<br>**Effect:** Users sign in again when the token expires, about 1 hour after signing in. | See [section 9](#9-qa-record) (anonymous, wrong role, invalid token): [QA4](#qa4), [QA6](#qa6), [QA10](#qa10), [QA34](#qa34) |
| <a name="d12"></a>D12<br>2026-12-17 | Use Next.js App Router.<br>**Why:** The App Router provides shared layouts and conventional routes for a new Next.js application. | **Alternative:** Pages Router.<br>**Effect:** Consistent navigation across role-specific screens. | [QA26](#qa26); inspect route structure |
| <a name="d13"></a>D13<br>2026-12-17 | Use Tailwind CSS and shadcn/ui.<br>**Why:** Reusable, customisable components reduce development effort. | **Alternative:** Tailwind alone; Material UI; Bootstrap.<br>**Effect:** Consistent interface and keyboard-accessible controls, subject to testing. | [QA30](#qa30) |
| <a name="d14"></a>D14<br>2026-12-17 | Use React state and Context only.<br>**Why:** The two dashboards share the signed-in identity. For this scope I could keep the rest of the state close to the relevant form or list without another library. | **Alternative:** TanStack Query; Redux Toolkit.<br>**Effect:** Loading, error and post-mutation refresh states must be managed explicitly. | [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA30](#qa30) |
| <a name="d15"></a>D15<br>2026-12-17 | Store the JWT in an HttpOnly cookie. [D46](#d46)–[D48](#d48) define who sets it and how it is sent.<br>**Why:** I wanted a page refresh to keep the user signed in without giving JavaScript access to the token. Because the browser sends the cookie automatically, the API also needs CSRF protection. | **Alternative:** React memory; sessionStorage; localStorage.<br>**Effect:** Session survives page refresh. | [QA34](#qa34), [QA35](#qa35) |
| <a name="d16"></a>D16<br>2026-12-17 | Issue a one-hour JWT without a refresh token.<br>**Why:** I accepted the inconvenience of signing in again after an hour to limit how long a copied token remains usable and avoid a separate refresh workflow. | **Alternative:** Refresh tokens; longer expiry.<br>**Effect:** Reauthentication on expiry; logout clears cookie but does not revoke a copied token. | [QA10](#qa10), [QA34](#qa34) |
| <a name="d17"></a>D17<br>2026-12-17 | Hash passwords with ASP.NET Core’s `PasswordHasher<TUser>`.<br>**Why:** The built-in hasher salts passwords and records the hash format version. | **Alternative:** BCrypt; Argon2id.<br>**Effect:** No plaintext passwords persisted. | [QA28](#qa28) |
| <a name="d18"></a>D18<br>2026-12-17 | Seed Mauritian public holidays for 2026 and 2027.<br>**Why:** The two years cover the current and following calendar year without a live dependency on another service. | **Alternative:** 2027 only; dynamic holiday API.<br>**Effect:** Unsupported years are rejected when holiday support is delivered. | [QA21](#qa21), [QA22](#qa22) |
| <a name="d19"></a>D19<br>2026-12-17 | Reject zero-working-day requests.<br>**Why:** A range with no working days represents no time off work. | **Alternative:** Allow zero-day requests.<br>**Effect:** Clear validation feedback for non-working-day ranges. | [QA36](#qa36) |
| <a name="d20"></a>D20<br>2026-12-17 | Keep balances separate by year. Reject cross-year requests and do not accrue or carry over leave.<br>**Why:** Independent allocations avoid splitting deductions across years. | **Alternative:** Single balance; split cross-year deductions; full accrual.<br>**Effect:** Employees submit separate requests for each year. | [QA37](#qa37), [QA38](#qa38) |
| <a name="d21"></a>D21<br>2026-12-17 | Lock the employee row in a PostgreSQL transaction for every leave change.<br>**Why:** Two submissions can arrive before either request exists. The employee row already exists, so both operations can lock the same row before checking overlaps or, in future, balances across types and years. | **Alternative:** Optimistic concurrency alone; serialisable transactions.<br>**Effect:** Concurrent invalid requests are rejected without partial changes. | [QA20](#qa20), [QA29](#qa29), [QA39](#qa39) |
| <a name="d22"></a>D22<br>2026-12-17 | Check the reviewed version and return HTTP 409 if the request has changed.<br>**Why:** A lock protects the save, but a manager may have opened the request minutes earlier. I wanted the API to reject a decision if the details had changed in the meantime. | **Alternative:** Approve latest details; remove editing.<br>**Effect:** Manager must reload and review changed details. | [QA24](#qa24), [QA29](#qa29) |
| <a name="d23"></a>D23<br>2026-12-17 | Use C# `DateOnly` and PostgreSQL `date` for leave and holiday dates. Store timestamps in UTC and use `Indian/Mauritius` for the business date.<br>**Why:** A day of leave should stay on the date the employee chose, wherever the browser is running. A decision, by contrast, happens at a specific instant. | **Alternative:** UTC business date; datetime for leave dates.<br>**Effect:** Consistent local date validation and timestamp display. | [QA40](#qa40) |
| <a name="d24"></a>D24<br>2026-12-17 | .NET 10 LTS, ASP.NET Core 10, C# 14, EF Core 10, Npgsql EF Core provider 10, Node.js 24 LTS, Next.js 16.x, React 19.x, Tailwind CSS 4.x, compatible stable shadcn/ui components, PostgreSQL 18.x and modern Docker Compose (v2 or v5); pin compatible patch versions during initialisation.<br>**Why:** Pinning compatible versions makes the supported stack reproducible. | **Alternative:** PostgreSQL 17; custom version selection.<br>**Effect:** Consistent reviewer setup. | [QA26](#qa26), [QA41](#qa41) |
| <a name="d25"></a>D25<br>2026-12-17 | Enable strict mode in TypeScript.<br>**Why:** Strict types make API contracts explicit and refactoring safer. | **Alternative:** JavaScript; non-strict TypeScript.<br>**Effect:** Fewer avoidable integration errors. | [QA41](#qa41) |
| <a name="d26"></a>D26<br>2026-12-17 | Use a simple layered backend: controllers, services and EF Core; DTOs (referred to as Contracts in this project), entities and dependency injection.<br>**Why:** I wanted to be able to follow a request from the HTTP endpoint to the leave rules and then to the database. For this application, three responsibilities were enough without splitting the backend into more projects. | **Alternative:** Clean Architecture; Vertical Slice Architecture.<br>**Effect:** Easier maintenance and diagnosis. | [QA42](#qa42) |
| <a name="d27"></a>D27<br>2026-12-17 | Treat measurable local performance targets under light load as a Should-have.<br>**Why:** I wanted a measurable target for local use without making a full load test a prerequisite for the assessment. | **Alternative:** Qualitative checks only; mandatory formal load testing.<br>**Effect:** Target responsive screens and API calls under modest load. | [QA43](#qa43) |
| <a name="d28"></a>D28<br>2026-12-17 | Design for desktop first, adapt to tablet widths and test selected WCAG 2.2 AA criteria.<br>**Why:** The design addresses the brief’s keyboard and desktop requirements without claiming full compliance. | **Alternative:** Desktop-only; full mobile experience.<br>**Effect:** Clear, accessible controls and feedback at desktop and tablet widths. | [QA30](#qa30), [QA44](#qa44) |
| <a name="d29"></a>D29<br>2026-12-17 | Handle exceptions centrally, return ProblemDetails and use structured `ILogger` console entries with correlation identifiers.<br>**Why:** A reviewer should be able to match an error on screen to a log entry without needing a stack trace or private leave details in the response. | **Alternative:** Basic handling; Serilog.<br>**Effect:** Actionable feedback without sensitive information or stack traces. | [QA45](#qa45) |
| <a name="d30"></a>D30<br>2026-12-17 | Give each role its own dashboard within a shared layout, with separate views for individual tasks.<br>**Why:** Each role can find its main tasks without navigating administration screens. | **Alternative:** Separate pages with sidebar navigation; single-page dashboards with modal forms.<br>**Effect:** Each role lands on relevant actions, with optional views only when delivered. | [QA46](#qa46) |
| <a name="d31"></a>D31<br>2026-12-17 | Show validation messages beside fields, brief success notifications and persistent errors. Ask for confirmation before final actions.<br>**Why:** Approving, rejecting and cancelling are final. I wanted users to have a chance to check the action before committing it and to know afterwards whether it succeeded. | **Alternative:** Inline feedback only; confirm rejection and cancellation only.<br>**Effect:** Users receive actionable feedback and must review changed requests before deciding again. | [QA47](#qa47), [QA44](#qa44), [QA45](#qa45) |
| <a name="d32"></a>D32<br>2026-12-17 | Deliver in stages, using an expanded risk register to decide what to tackle first.<br>**Why:** I used the register to identify what could break the core journey and how to check it. This left time to test both outcomes before taking on optional features. | **Alternative:** Critical risks only.<br>**Effect:** A coherent core journey takes precedence over optional features. | [3.6 Risks](#36-risks), [QA31](#qa31), [QA32](#qa32) |
| <a name="d33"></a>D33<br>2026-12-17 | Use xUnit, WebApplicationFactory and PostgreSQL Testcontainers for API tests. Check the frontend manually.<br>**Why:** I needed to know what PostgreSQL would actually do when two operations waited for the same row. A test of the calculation alone could not tell me whether the transaction and lock worked. | **Alternative:** Dedicated PostgreSQL test database; Playwright; manual QA only.<br>**Effect:** The plan improves regression coverage without committing a browser suite. Later Playwright runs used temporary scripts. | [QA33](#qa33), [QA29](#qa29), [QA39](#qa39) |
| <a name="d34"></a>D34<br>2026-12-17 | Check the frontend, API and database manually during development and repeat the core checks in a final regression.<br>**Why:** Early checks expose integration defects and provide the end-to-end evidence the brief requires. | **Alternative:** Concentrate QA at the end.<br>**Effect:** More reliable cross-role workflows and failure recovery. | [3.7](#37-verification-plan), [QA32](#qa32) |
| <a name="d35"></a>D35<br>2026-12-17 | Apply a Definition of Done to each task and a separate readiness checklist before submission.<br>**Why:** Each task needs evidence of completion, not just a final checklist. | **Alternative:** Submission checklist only.<br>**Effect:** Reduces incomplete or unverified functionality. | [Definition of Done](#definition-of-done), [QA31](#qa31), [QA32](#qa32) |
| <a name="d36"></a>D36<br>2026-12-17 | Plan around a flexible 24-hour budget and record actual effort separately.<br>**Why:** The budget protects time for design, delivery, QA and handover within seven calendar days. | **Alternative:** No fixed budget; custom allocation.<br>**Effect:** Optional features can be deferred to protect the complete core journey. | [Planning budget](#planning-budget), [QA32](#qa32) |
| <a name="d37"></a>D37<br>2026-12-17 | Generate `bigint` primary keys for accounts and requests. Use email addresses for sign-in.<br>**Why:** Numeric keys simplify relationships, while email gives users a familiar way to sign in. | **Alternative:** UUIDs; username.<br>**Effect:** Users sign in by email; identifiers are not treated as access controls. | [QA10](#qa10), [QA5](#qa5), [QA27](#qa27) |
| <a name="d38"></a>D38<br>2026-12-17 | Keep leave types in a separate reference table.<br>**Why:** A reference table gives each type a stable code and an explicit relationship to requests. | **Alternative:** Enum only.<br>**Effect:** Annual and sick leave are identifiable choices. | [QA1](#qa1), [QA19](#qa19) (conditional balance) |
| <a name="d39"></a>D39<br>2026-12-17 | Store final decision metadata directly on the leave request.<br>**Why:** There is only one final decision per request. Keeping the outcome, manager and timestamp on that row avoids a second record that would have to stay in step with it. | **Alternative:** Separate decisions table.<br>**Effect:** The saved outcome identifies the manager and the time of the decision. | [QA2](#qa2), [QA3](#qa3), [QA14](#qa14) |
| <a name="d40"></a>D40<br>2026-12-17 | Store allocated and remaining days per employee, leave type and year when balances are delivered.<br>**Why:** Stored totals make the available balance easy to read and allow the reservation to change atomically. | **Alternative:** Derive remaining dynamically.<br>**Effect:** Yearly available balance reflects active requests. | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) |
| <a name="d41"></a>D41<br>2026-12-17 | Compare inclusive calendar ranges for active requests. If half days are available, allow opposite halves of the same date.<br>**Why:** I treated “Do these dates overlap?” and “How many working days are taken?” as separate questions. Friday to Sunday and Sunday to Monday share Sunday even though it contributes nothing to either duration. | **Alternative:** Compare working-day periods only.<br>**Effect:** Shared non-working dates also conflict; compatible opposite halves remain allowed. | [QA17](#qa17), [QA25](#qa25), [QA39](#qa39) |
| <a name="d42"></a>D42<br>2026-12-18 | Separate authentication, employee and manager controllers; use a shared LeaveRequestService for both roles.<br>**Why:** The two roles have different permissions, but their actions affect the same request. I wanted one place to check whether a pending request can still change. | **Alternative:** Combined leave controller; separate role-specific services.<br>**Effect:** Consistent workflows and access checks. | [QA4](#qa4), [QA5](#qa5), [QA42](#qa42) |
| <a name="d43"></a>D43<br>2026-12-18 | Keep date calculations in a separate `LeaveCalculator` class with no side effects.<br>**Why:** Given the same dates and rules, the answer should be the same. Keeping the calculation independent of the database makes boundary cases easy to test. | **Alternative:** Embed calculations in request service.<br>**Effect:** Consistent working-day calculations. | [QA17](#qa17), [QA18](#qa18), [QA21](#qa21), [QA25](#qa25) |
| <a name="d44"></a>D44<br>2026-12-18 | If implemented, `LeaveBalanceService` must use the same `DbContext` and transaction as the request service. It must not commit independently.<br>**Why:** The balance logic stays separate while all related changes still commit together. | **Alternative:** Balance logic inside request service.<br>**Effect:** A failed request must not leave a partial reservation or restore days twice. | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38), [QA42](#qa42) |
| <a name="d45"></a>D45<br>2026-12-18 | Use EF Core DbContext directly in services without generic repositories.<br>**Why:** EF Core already tracks changes and saves records. I could not justify adding a generic repository just to pass those calls through. | **Alternative:** Generic repository abstraction.<br>**Effect:** Easier maintenance and explanation. | [QA42](#qa42) |
| <a name="d46"></a>D46<br>2026-12-18 | The browser calls ASP.NET Core directly using CORS with credentials. There is no forwarding layer, backend for the frontend (BFF) or reverse proxy.<br>**Why:** The API already handles authentication and leave rules. Sending the same request through Next.js first would add another step without changing who makes the decision. | **Alternative:** Next.js Route Handlers; reverse proxy.<br>**Effect:** Browser can call the API directly; only the backend owns authentication and business rules. | [QA1](#qa1), [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) |
| <a name="d47"></a>D47<br>2026-12-18 | ASP.NET Core sets and clears a host-only HttpOnly JWT cookie with SameSite=Lax and Path=/api. Require Secure over HTTPS and allow an exception only for local HTTP.<br>**Why:** The session survives a reload without exposing the token to JavaScript during its one-hour lifetime. | **Alternative:** SameSite=Strict; JavaScript-accessible token storage.<br>**Effect:** Reloading retains the session. Signing out clears the cookie but cannot invalidate a copied token. | [QA10](#qa10), [QA34](#qa34) |
| <a name="d48"></a>D48<br>2026-12-18 | Require the exact configured Origin and a custom header on unsafe browser requests, including sign-in and sign-out. ASP.NET Core checks both.<br>**Why:** CORS controls which responses a browser can share. I still needed the API to reject unwanted changes before saving anything, without maintaining a second token store. | **Alternative:** Signed session-bound double-submit token.<br>**Effect:** Legitimate requests succeed; forged or incomplete requests are rejected. | [QA35](#qa35), [QA45](#qa45) |
| <a name="d49"></a>D49<br>2026-12-18 | Publish frontend and API ports on loopback only; PostgreSQL has no published host port.<br>**Why:** Reviewers can use both the browser and API locally without normally exposing them to other devices on the network. | **Alternative:** Frontend-only exposure with proxy; all-interface bindings.<br>**Effect:** Both application services accessible locally; database inspected inside Compose. | [QA26](#qa26), [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) |
| <a name="d50"></a>D50<br>2026-12-19 | Provide Annual and Sick leave for 2026 and 2027 only. Reject new requests outside these years and stop the upgrade for unsupported history, including terminal requests.<br>**Why:** A valid date is not evidence of an entitlement. | **Alternative:** Automatically allocate future years.<br>**Effect:** Later years need explicit approval. A test-only allocation preserves the finite-date boundary check without changing application policy. | [Q14](#q14), [R17](#r17), [QA38](#qa38), [QA49](#qa49) |
| <a name="d51"></a>D51<br>2026-12-19 | Stop initialisation if Pending and Approved days exceed the allocation. Preserve the original requests.<br>**Why:** Setting a negative result to zero would hide the excess. | **Alternative:** Increase the allocation automatically.<br>**Effect:** An exception requires separate approval and a documented employee, type and year rule in both the allocation policy and preflight, with a restart test. None is approved. | [D40](#d40), [K7.1](#k7-1), [QA49](#qa49) |
| <a name="d52"></a>D52<br>2026-12-19 | Insert missing balances from saved usage and compare existing ones without overwriting them.<br>**Why:** Resetting a balance could conceal a faulty writer or a previous incorrect deduction. | **Alternative:** Recalculate and overwrite every row at startup.<br>**Effect:** A mismatch stops startup. Investigate its cause and obtain approval before any repair. | [R7](#r7), [K7.1](#k7-1), [QA27](#qa27), [QA49](#qa49) |
| <a name="d53"></a>D53<br>2026-12-21 | Use the officially published provisional date of 10 March 2027 for Eid-Ul-Fitr and label it separately from the name.<br>**Why:** Omitting it would contradict the published calendar. | **Alternative:** Wait for confirmation.<br>**Effect:** Review official confirmation and apply any [correction](#mauritius-public-holidays) explicitly. | [A3](#a3), [K6](#k6), [QA21](#qa21) |
| <a name="d54"></a>D54<br>2026-12-21 | Apply the calendar to new submissions only.<br>**Why:** Changing a saved charge could change a reservation or refund without a user action. | **Alternative:** Reprice existing requests.<br>**Effect:** Reads, reconciliation and refunds use the saved duration even after a calendar correction. | [R7](#r7), [D52](#d52), [QA19](#qa19), [QA49](#qa49) |
| <a name="d55"></a>D55<br>2026-12-21 | If the calendar preview fails, hide both estimates and allow otherwise valid submissions.<br>**Why:** A failed preview does not establish whether the API can reserve leave. | **Alternative:** Block the form or estimate weekdays alone.<br>**Effect:** Offer retry, retain current balances and refuse to save if the server cannot verify the calendar. | [FR-09](#fr-09), [QA36](#qa36), [QA45](#qa45) |
| <a name="d56"></a>D56<br>2026-12-21 | Combine coincident holiday names on one date.<br>**Why:** Both observances matter to the reader, but a working day can be excluded only once. | **Alternative:** Store separate events.<br>**Effect:** One date key, including both names on 1 February 2026. | [R6](#r6), [QA21](#qa21), [QA27](#qa27) |
| <a name="d57"></a>D57<br>2026-12-21 | Use [Mailpit](#decision-emails-in-mailpit) for local capture.<br>**Why:** Reviewers can inspect real SMTP messages without external accounts. | **Alternative:** External delivery.<br>**Effect:** A shared synthetic inbox, not employee mailboxes. | [FR-13](#fr-13), [K3.12](#k3-12), [QA55](#qa55) |
| <a name="d58"></a>D58<br>2026-12-21 | Await one bounded attempt after commit and transaction disposal.<br>**Why:** SMTP must not hold employee locks or undo decisions. | **Alternative:** A transactional outbox.<br>**Effect:** Some response latency and no durable retry after failure. | [R21](#r21), [R22](#r22), [K12](#k12), [QA53](#qa53), [QA54](#qa54) |
| <a name="d59"></a>D59<br>2026-12-21 | Use MailKit and MimeKit.Core for one message with HTML and plain-text alternatives.<br>**Why:** Both formats share one set of saved facts. | **Alternative:** Separate templates and a template engine.<br>**Effect:** A small renderer must encode dynamic HTML itself. | [QA50](#qa50)–[QA52](#qa52) |
| <a name="d60"></a>D60<br>2026-12-21 | Read shared Approved and Rejected requests on opening history. Order by decision time then ID, both descending. Keep the selected outcome when returning from details.<br>**Why:** Managers can recover earlier outcomes after sign-out without relying on the last notification. | **Alternative:** A separate history store would duplicate saved decisions. **Effect:** Filtering the complete list locally is simple for the assessment but the response grows with the number of decisions. | [FR-10](#fr-10), [R12](#r12), [QA12](#qa12) |
| <a name="d61"></a>D61<br>2026-12-22 | Use Zinc surfaces, Indigo actions and shared semantic colours. Apply the [shadcn approach](https://ui.shadcn.com/docs/dark-mode/next) with next-themes 0.4.6 outside authentication. | **Why:** Its early script sets the root class before hydration and follows system changes. Only the preference persists in browser storage. **Alternative:** maintain separate preference, media and first-paint scripts. | [D13](#d13), [NFR-06](#nfr-06), [QA44](#qa44) |
| <a name="d62"></a>D62<br>2026-12-22 | Filter the employee's own saved requests locally by status, independently of balance year. Keep the shared manager outcome filter across refresh and return. | **Why:** The lists are already loaded. Additional endpoints would duplicate the existing reads. Only a fresh Pending detail can lead to a decision. | [D30](#d30), [D60](#d60), [QA12](#qa12), [QA46](#qa46) |
| <a name="d63"></a>D63<br>2026-12-22 | Deliberately remove [FR-11](#fr-11) from assessment scope. Retain its original definition, [R11](#r11), [UC-07](#uc-07) and conditional design for traceability. | **Why:** Employees can cancel a Pending request and submit a replacement. These are separate actions, not an atomic edit. I prioritised frontend quality, accessibility, reliability and verification. | [QA23](#qa23), [QA24](#qa24) |

---

## 5. Framework and technology choices

The brief required PostgreSQL and Docker Compose but left me a choice of backend. With seven days available, I chose C# so I could spend more time on the leave rules and less time learning a new framework.

| Layer | Choice | Why | Trade-off |
|---|---|---|---|
| Backend API | ASP.NET Core 10 (.NET 10 LTS, C# 14) | ASP.NET Core supplies the authentication and role policies I needed. EF Core handles database migrations. | This differs from the company’s Django stack, which the brief made optional. |
| Decision email | [MailKit 5.1.1](https://www.nuget.org/packages/MailKit/5.1.1) and [MimeKit.Core 5.1.1](https://www.nuget.org/packages/MimeKit.Core/5.1.1) | Asynchronous SMTP and multipart composition without the full cryptography package. | [Local capture](#d57) tests message creation, not external delivery. |
| Frontend | Next.js 16.x, React 19.x, Node.js 24 LTS (App Router; [D12](#d12)) | I already use the frontend stack named in the brief. The App Router lets both dashboards share a layout. | Next.js serves the interface. The browser calls the API directly, so the API must allow the frontend origin and credentials ([D46](#d46)). |
| UI styling | Tailwind CSS 4.x and compatible stable shadcn/ui components ([D13](#d13)) | I could reuse the same form controls and confirmation dialogs across both dashboards. | Reusable components still need keyboard, focus and contrast checks. |
| Frontend state | React state and Context ([D14](#d14)) | The application needs to share the current identity, but each screen can manage its own form and list. | The UI has to handle loading, errors and refreshing the list after a change. |
| Database | PostgreSQL 18.x (required) | Transactions let the API save the decision and its supporting details together. | The database needs migrations and a persistent volume. |
| Authentication | API-issued JWT in an ASP.NET Core-managed HttpOnly cookie | The API can verify the signed token without a session table. Page scripts cannot read the cookie. | The token expires after one hour without refresh. Signing out clears the cookie but cannot revoke a copy. The API checks the exact origin and a custom header. The host-only cookie uses SameSite=Lax, Path=/api and Secure over HTTPS, with an explicit local HTTP exception. See [D15](#d15)–[D17](#d17), [D46](#d46)–[D48](#d48). |
| Containers | Modern Docker Compose (v2 or v5; required) | A reviewer can start the frontend, API and database together without installing each runtime on the host. | The setup instructions still need to record which versions were tested. |
| Object–relational mapping and migrations | EF Core 10 and Npgsql EF Core provider 10 | Npgsql lets EF Core work with PostgreSQL on the chosen .NET runtime. | The provider and EF Core versions must be compatible before they are pinned. |
| Frontend language | Strict TypeScript ([D25](#d25)) | Explicit types let the compiler catch mismatches between the API contract and the fields a screen expects. | The types need to stay in step with the API and pass the build checks. |
| Backend structure | Simple layered architecture ([D26](#d26)) | Controllers handle HTTP, services apply the rules and manage transactions, and EF Core saves the changes. | The services use EF Core directly. I chose that dependency over adding another project or a generic repository. |
| Error handling and logging | ASP.NET Core ProblemDetails and ILogger ([D29](#d29)) | A trace ID connects a structured error response to the corresponding console log entry. | The assessment setup has no external logging service. |
| Automated API tests | xUnit, WebApplicationFactory and PostgreSQL Testcontainers ([D33](#d33)) | The tests call the API and check how PostgreSQL handles constraints, competing writes and failed transactions. | These checks need Docker, isolated test data and compatible package versions. |

In previous collaborative projects, I encountered compatibility issues when team members used different Linux distros, system libraries and SDK versions. Software that built successfully on one developer's machine did not always build or run correctly on another.

This experience influenced my decision to use Docker along with pinned dependency versions, committed lockfiles and explicit Docker image version tags. I wanted to minimise environment-related inconsistencies and ensure that a reviewer starting from a clean checkout could reproduce the development environment with minimal configuration.. See [QA41](#qa41) for versions and build checks and [QA42](#qa42) for the division of responsibilities between layers.

---

## 6. The journey

The quickest way to review the application is to follow a request from submission to decision and then sign back in as its owner. The [journey map](#31-journey-map) shows what I planned. The screens below cover submission, cancellation, manager review and saved outcomes. See the [requirements](#39-requirements) and [QA record](#9-qa-record) for the expected and observed results.

### Employee

The [employee interface](#try-the-employee-interface) uses focused views within `/employee`. Users see only their own requests, newest first. The API supplies the duration, status and decision data; manager names are not in the employee contract. Switching views or reloading discards unsaved form input.

### Manager

After signing in, the manager lands on the [shared pending review queue](./frontend/src/components/manager-dashboard.tsx), oldest first. Each row identifies the employee by display name and ID and includes the request number. They open request details, review the current version and confirm approval or rejection; rejection requires a non-blank reason. The queue refreshes after a successful decision. If a request has changed, the manager must reload and review the new details before confirming again. Opening **Decision history** fetches all saved decisions. Filter by All, Approved or Rejected, then open a read-only outcome. **Back to history** retains the filter. **Refresh** retries a failed read without repeating a decision. Employee-specific history is a [future idea](#future-ideas), not part of this workflow.

### Screens

| Screen | Who | Purpose | Planned states / feedback |
|---|---|---|---|
| Login | Guest (unauthenticated user) | Authenticate and redirect by role | Submitting, invalid credentials, session-expiry explanation |
| Employee dashboard / my requests | Employee | View own requests, select a balance year and start a request | Loading, empty, persistent error, text status, refresh after submission |
| New request | Employee | Submit full-day or half-day Annual or Sick leave | Availability for the requested year, inline validation, submitting, success toast, persistent API errors |
| Request details | Employee | See dates, stored duration, outcome and applicable reason; cancel only while Pending | Loading, error, refresh, confirmation, saved status, return to list |
| Manager dashboard / review queue | Manager | View shared pending requests | Loading, empty, error, refresh after decision |
| Decision details | Manager | Review request, approve or reject | Required rejection reason, confirmation, submitting, conflict/review again, success or persistent error |
| Decision history (Should) | Manager | Filter approvals and rejections and read saved details | Loading, empty, error; saved decision metadata |

While a change is being saved, the interface disables repeat submissions. Validation messages identify the affected field. A short notification (toast) confirms success, while errors remain visible and explain what to do next. Retry only when it is safe. If the session expires, the user returns to sign-in with an explanation.

After approval or rejection, the API attempts a [decision email](#fr-13). The manager's confirmation concerns the saved outcome, not email delivery. The employee can always sign back in to check the result.

Approval, rejection and cancellation require confirmation because they are final. Dismissing the dialog leaves the request unchanged. See [QA46](#qa46) and [QA47](#qa47).

---

## 7. Rules and assumptions

The [planned rules](#34-proposed-rules) and [requirements](#39-requirements) include optional features. This table lists the rules the MVP enforces and links them to the [QA record](#9-qa-record).

| ID | Rule or assumption | Enforced where | Tested by (QA ID) |
|---|---|---|---|
| [R1](#r1) | Any manager may review and decide a Pending request from either employee. The queue does not include decision history. | Protected UI, API role and current-manager checks | [QA4](#qa4), [QA8](#qa8), [QA12](#qa12) |
| [R2](#r2) | Rejection requires a non-blank, NUL-free reason. The API trims it. | Confirmation dialog, API and database constraints | [QA3](#qa3), [QA13](#qa13) |
| [R5](#r5), [R13](#r13), [R15](#r15), [R18](#r18), [R19](#r19) | Only the owner can cancel Pending leave. The system retains the cancelled record, releases the dates and removes it from manager review. | [Confirmation](./frontend/src/components/cancellation-dialog.tsx), [service](./backend/Leave/LeaveRequestService.cs) and PostgreSQL | [QA15](#qa15), [QA17](#qa17), [#15 evidence](#issue-15-cancellation-verification) |
| [R14](#r14), [R18](#r18), [R19](#r19) (decisions) | The API checks the reviewed version while holding the employee lock. It saves the manager ID, timestamp, outcome and new version together. | [UI](./frontend/src/components/decision-dialog.tsx), [API](./backend/Leave/LeaveRequestService.cs) and PostgreSQL | [QA14](#qa14), [QA29](#qa29), [#14 evidence](#issue-14-manager-frontend-verification) |
| [R3](#r3), [R4](#r4), [R7](#r7), [R17](#r17) | Each employee has 22 Annual and 15 Sick days per supported year. Submission reserves days. Approval leaves availability unchanged. Rejection or cancellation restores the original duration. | [Balance service](./backend/Leave/LeaveBalanceService.cs) and [employee display](./frontend/src/components/leave-balances.tsx) | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38), [QA49](#qa49) |
| [R5](#r5), [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20) | The API rejects past start dates, active overlaps and ranges that span years or contain no working days. It uses the Mauritius business date, date-only values and UTC timestamps. New requests exclude weekends and [public holidays](#fr-09) once, without shortening the overlap period. | Submission API and database constraints | [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| [R9](#r9) | The [calendar](#mauritius-public-holidays) covers 2026 and 2027. The API rejects other years before checking for zero working days. | Employee calendar and submission endpoints | [QA21](#qa21), [QA22](#qa22) |
| [R5](#r5), [R10](#r10) | Morning and Afternoon each cost 0.5 on one working date. Only opposite halves may share a date, even across leave types. | [Calculator](./backend/Leave/LeaveCalculator.cs), [form](./frontend/src/components/leave-form.tsx) and existing duration constraint | [QA17](#qa17), [QA25](#qa25), [QA39](#qa39) |
| [R8](#r8), [R15](#r15) | Only employees can use employee endpoints, and only their own requests are returned. | API policy and owner-scoped queries | [QA5](#qa5), [QA11](#qa11) |
| [R18](#r18), [R19](#r19) (creation) | The API locks the employee row before the final checks and saves the Pending request at version 1 in the same transaction. | Submission API and PostgreSQL | [QA1](#qa1), [QA39](#qa39) |
| [R21](#r21), [R22](#r22) | Only committed manager decisions trigger best-effort email. | Manager controller and notification service | [QA50](#qa50)–[QA55](#qa55) |

---

## 8. Task tracking and evidence

**Tracker:** [Leave Management System](https://github.com/users/aspyring/projects/2) (access may be restricted). [Issue list](https://github.com/aspyring/leave/issues?q=is%3Aissue).

The GitHub command-line interface (CLI) confirmed [#12](https://github.com/aspyring/leave/issues/12) requires guest redirection and role-specific navigation. Its dependencies [#6](https://github.com/aspyring/leave/issues/6) and [#8](https://github.com/aspyring/leave/issues/8) were closed. See the board and dated evidence in this section.

GitHub CLI confirmed [#13](https://github.com/aspyring/leave/issues/13) depends on closed [#9](https://github.com/aspyring/leave/issues/9) and [#12](https://github.com/aspyring/leave/issues/12) (merged via [#29](https://github.com/aspyring/leave/pull/29) and [#31](https://github.com/aspyring/leave/pull/31); manager API via [#30](https://github.com/aspyring/leave/pull/30)). Completion means seeing the saved outcome and any rejection reason after signing in again. [#18](https://github.com/aspyring/leave/issues/18) depends on [#9](https://github.com/aspyring/leave/issues/9) and checks that Friday to Monday counts as two days in both the API and the UI. At the end of [#13](https://github.com/aspyring/leave/issues/13) the UI displayed only the saved `daysTaken` value. See [#18 verification](#issue-18-working-day-consistency) for the subsequent preview and [QA18](#qa18) sign-off. No issue or board changes.

GitHub CLI confirmed [#14](https://github.com/aspyring/leave/issues/14): approve and reject in the browser and let the employee see the result. Dependencies [#10](https://github.com/aspyring/leave/issues/10) and [#12](https://github.com/aspyring/leave/issues/12) merged via [#30](https://github.com/aspyring/leave/pull/30) and [#31](https://github.com/aspyring/leave/pull/31); [#13](https://github.com/aspyring/leave/issues/13) merged via [#32](https://github.com/aspyring/leave/pull/32). [#16](https://github.com/aspyring/leave/issues/16) was reserved at that point for displaying and checking the decision time and manager ID for **both** roles. The employee sees an ID and time, not a manager name. The pending-only manager API does not return terminal details. No issue or board changes.

Each task is a GitHub issue with an outcome, a completion check and dependencies. The board moves issues through Planned, In progress and Done. Extra ideas are issues labelled `idea`, plus `implemented` or `not-implemented`. Reference the applicable requirement and QA IDs in each issue; apply the [Definition of Done](#definition-of-done) before closing it. Record actual issue links, board snapshots and PR evidence as work proceeds.

### Future ideas

The following ideas were originally outside the committed assessment scope. The plan was to track each idea in the project backlog as a separate GitHub issue labelled `idea` and `not-implemented`. Only [IDEA-01](#idea-01) was found in the issue list on 2026-12-18.

| ID | Idea / outcome | Dependencies | Status / issue |
|---|---|---|---|
| <a name="idea-01"></a>IDEA-01 | Notify employees by email when a decision is made. | [FR-04](#fr-04), [FR-05](#fr-05) | Originally not implemented. Promoted on 21 December 2026 and [verified locally](#decision-email-verification) as [FR-13](#fr-13); [#26](https://github.com/aspyring/leave/issues/26) |
| <a name="idea-02"></a>IDEA-02 | Allow a manager to select an employee and view that employee's leave request history. Search and filters by status, type or year are optional proposals, not confirmed requirements. | [FR-01](#fr-01), [FR-04](#fr-04), [FR-10](#fr-10), [NFR-04](#nfr-04) | Not implemented; issue link pending |

For [IDEA-02](#idea-02), a future completion check is that an authorised manager sees only the selected employee's correct history and unauthorised callers cannot access it. Keep the feature deferred unless explicitly brought into scope.

### Dated evidence

**22 December 2026.** [#50](https://github.com/aspyring/leave/pull/50) merged the frontend work into main. The agent checked the [live board and PR evidence](#q20-handover) during [#20](https://github.com/aspyring/leave/issues/20).

| Date | What it shows | Link |
|---|---|---|
| Committed 2026-12-18 | Planning state ([#4](https://github.com/aspyring/leave/issues/4) in progress, [#6](https://github.com/aspyring/leave/issues/6) still Todo); capture date not established | [Board image](./docs/evidence/github-projects-board.jpg) |
| 2026-12-18 | Implementation progress (not a board screenshot) | [Manager API merge](https://github.com/aspyring/leave/pull/30), [browser evidence](#issue-14-manager-frontend-verification) |
| Pending | Final board snapshot | [#25](https://github.com/aspyring/leave/issues/25) |

### Pull request

| PR | What changed | Validation evidence |
|---|---|---|
| [#27](https://github.com/aspyring/leave/pull/27) | Schema and seed, merged [25077d8](https://github.com/aspyring/leave/commit/25077d8) | PR links [database checks](#issue-7-database-verification). |
| [#28](https://github.com/aspyring/leave/pull/28) | Authentication, merged [c1fc432](https://github.com/aspyring/leave/commit/c1fc432) | PR reports 42 tests; [original results](#issue-8-authentication-verification). |

[Main history](https://github.com/aspyring/leave/commits/main/) was inspected on 18 December 2026. Issue [#6](https://github.com/aspyring/leave/issues/6) went directly to main ([f522e86](https://github.com/aspyring/leave/commit/f522e86)). The following changes were included in [74b97ea](https://github.com/aspyring/leave/commit/74b97ea).

| Issues | Merged pull requests, in the same order |
|---|---|
| [#7](https://github.com/aspyring/leave/issues/7), [#8](https://github.com/aspyring/leave/issues/8), [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10) | [#27](https://github.com/aspyring/leave/pull/27), [#28](https://github.com/aspyring/leave/pull/28), [#29](https://github.com/aspyring/leave/pull/29), [#30](https://github.com/aspyring/leave/pull/30) |
| [#12](https://github.com/aspyring/leave/issues/12), [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14), [#15](https://github.com/aspyring/leave/issues/15), [#16](https://github.com/aspyring/leave/issues/16) | [#31](https://github.com/aspyring/leave/pull/31), [#32](https://github.com/aspyring/leave/pull/32), [#33](https://github.com/aspyring/leave/pull/33), [#34](https://github.com/aspyring/leave/pull/34), [#35](https://github.com/aspyring/leave/pull/35) |
| [#18](https://github.com/aspyring/leave/issues/18) | [#36](https://github.com/aspyring/leave/pull/36) |

Issue [#11](https://github.com/aspyring/leave/issues/11) is closed and cites [#28](https://github.com/aspyring/leave/pull/28), [#27](https://github.com/aspyring/leave/pull/27). Both pull requests were described, validated and merged, but no explicit self-review record was found in merged PR descriptions, comments or reviews. Candidate confirmation is still needed.

**Open issues at that review.** The balance feature ([#17](https://github.com/aspyring/leave/issues/17)) is a Should, not a prerequisite for the mandatory workflow. Issue [#19](https://github.com/aspyring/leave/issues/19) covers mandatory feedback and keyboard checks but also depends on [#17](https://github.com/aspyring/leave/issues/17).

- Issues [#20](https://github.com/aspyring/leave/issues/20), [#21](https://github.com/aspyring/leave/issues/21) cover QA and retesting. Issues [#22](https://github.com/aspyring/leave/issues/22), [#23](https://github.com/aspyring/leave/issues/23) cover final documentation and actual effort.
- The final clean checkout ([#24](https://github.com/aspyring/leave/issues/24)) follows [#21](https://github.com/aspyring/leave/issues/21) and [#22](https://github.com/aspyring/leave/issues/22). Issue [#25](https://github.com/aspyring/leave/issues/25) covers the final snapshot and submission. Issue [#26](https://github.com/aspyring/leave/issues/26) is a deferred idea.

The intermediate regression did not close these tasks or change the board.

---

## 9. QA record

<a name="qa20-final"></a>
### Final regression — 22 December 2026

**52 Pass, 2 Fail and 1 Not Tested across 55 scenarios.** The two failures are evidence gaps in [delivery](#qa31) and [handover](#qa32), not broken leave workflows. The [pending edit](#qa23) was excluded under [D63](#d63). [QA24](#qa24) counts only the stale-decision check as a pass; its editing cases are **Not Tested**. No application failure remained open after the [role-switch retest](#b28).

For [#20](https://github.com/aspyring/leave/issues/20), the agent started at [`92a1157`](https://github.com/aspyring/leave/commit/92a1157ffef8c7012342ab605ce53acbf7cb8efa), the merge of [#50](https://github.com/aspyring/leave/pull/50) closing [#19](https://github.com/aspyring/leave/issues/19). The final application source corresponds to local revision `ed040bd`. The dated entry in each row is the current assessment. Earlier observations remain for comparison; their references to deferred features describe the build at that time. Browser automation, direct HTTP requests, independent SQL and mailbox reads below were agent work, not [candidate sign-off](#candidate-performed-manual-qa).

[Build](#q20-build) · [Browser](#q20-journeys) · [API](#q20-api) · [Database](#q20-persist) · [Concurrency](#q20-races) · [Mail](#q20-mail) · [Performance](#q20-performance) · [Scope](#q20-scope) · [Handover](#q20-handover)

<a name="q20-build"></a>
#### Builds and automated regression

The baseline and corrected source each passed the [documented checks](#tests). For each of `backend/Leave.Api.csproj` and `backend.tests/Leave.Api.Tests.csproj`, the agent ran `dotnet restore <project> --locked-mode` and `dotnet build <project> --no-restore -c Release -p:GenerateDocumentationFile=true`. Both builds had zero warnings and errors. Parsing the generated XML found 319 API and 263 test members. After `dotnet tool restore`, `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/Leave.Api.csproj` reported no pending model changes. The Release run of `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release` passed **248, failed 0, skipped 0** on each revision.

In the frontend, `npm ci --no-audit` installed 552 packages, warning that pinned ESLint 9.39.5 is deprecated. `node --test *.test.mjs` passed **43, failed 0, skipped 0** on each run. `npm run lint -- --max-warnings 0`, `npm run typecheck`, `npm run build` and both production Compose builds succeeded. Node reported a module-format detection warning when the browser fixture imported TypeScript. No dependency, schema or allocation change was necessary.

The agent traced [browser requests](./frontend/src/lib/api.ts) directly to the API, not through Next.js. [Request processing](./backend/Leave/LeaveRequestService.cs) owns saving and committing. The [balance helper](./backend/Leave/LeaveBalanceService.cs) shares the scoped context. The [manager controller](./backend/Controllers/ManagerLeaveController.cs) only calls notification after a successful return and transaction disposal. This supports [D42](#d42)–[D46](#d46) and [D58](#d58); the [lock test](#q20-races) checks the runtime boundary.

<a name="q20-journeys"></a>
#### Browser journeys and role changes

The agent ran the [journey](./frontend/journeys.mjs) before the [accessibility script](./frontend/accessibility.mjs) on each fresh installation. For the corrected run, use the [browser setup](#running-the-accessibility-regression) with the secondary ports below. Before sign-in, confirm zero requests and a fresh sequence, then set the second synthetic employee's display name to 120 capital Zs as in the [original fixture](#audit19-results). Run `node journeys.mjs --secondary` followed by `node accessibility.mjs --secondary` from the frontend. Omit the flag on the original isolated ports. Do not pre-create the accessibility records: the journey creates them.

For the secondary run, replace the three bindings in the browser setup with `127.0.0.1:13211:3000`, `127.0.0.1:18211:8080` and `127.0.0.1:18212:8025`. Set `FRONTEND_ORIGIN=http://localhost:13211` and `NEXT_PUBLIC_API_BASE_URL=http://localhost:18211` before building. In the new disposable database only, run `UPDATE users SET display_name = repeat('Z', 120) WHERE email = 'employee2@example.test';` and check that exactly one row changed.

The [shared browser clock](./frontend/fixture-clock.mjs) introduced in `d0862c0` anchors the calendar three days before Christmas in the first supported year. Freezing before loading the Los Angeles picker initially opened November instead of December, before any writes. Loading the zoned calendar first fixed the harness. Advancing the mounted form to 20:00 UTC invalidated 22 December. The API still uses its real clock: for the January writes and the insufficient-balance probe the business date must be **no later than 4 January 2027**. Once past that window, reproduce this historical fixture in a dedicated time-controlled test environment, not by changing the development machine or production policy. The December lifecycle probes below used 22 December 2026. This is not a rolling entitlement window.

Both uninterrupted journeys completed. The browser saved `#1`–`#6`, warned about excess Sick leave, prevented an overlapping range, accepted opposite periods, and handled cancellation before a stale approval. The provisional March holiday reduced the preview to two days. An intercepted late 401 did not replace the new form. Aborting submission sent just one attempt despite repeated Enter. Dropping the committed response for `#6` showed uncertainty, not success; the manager and owner then read Rejected. Repeated holiday and availability reads recovered on request. Injection tests are not evidence of service outages.

Additional Chromium checks used fresh sign-ins, real wrong credentials and direct route visits. The [owner list](./docs/evidence/qa20/owner.png) retained 2027 while Pending, Approved, Rejected and Cancelled isolated `#4`, `#1`, `#2` and `#3` respectively. All restored the four rows. The manager retained Rejected on refresh and return from read-only details. The [original 70-row audit](#final-frontend-coverage-audit) supplies historical evidence for other permutations, including real 200% zoom. The role-switch fix changed session revalidation, not layout, filters, zoom or theme controls. The earlier audit was not counted as 70 new tests.

After the [persistence checkpoint](#q20-persist), interrupted cancellation and rejection on `#14` followed by failed reads hid unsafe actions until refresh. A blank reason returned focus to the field. The unsent draft survived the failed rejection. The browser then lost the successful responses to submission and cancellation of `#15`. It reported uncertainty and recovered the saved Cancelled state, without a second write. A competing submission for `#16` made the displayed availability stale. The form reported the 409 overlap. The manager then saw approval success alongside a failed queue refresh. The owner's losing cancellation showed Approved with no new cancel action.

The corrected run completed 48 axe scans with zero reported violations and 288 width checks (320, 390, 768, 1,024, 1,280 and 1,440 CSS pixels). Checks covered System changes, saved Light and Dark choices, tab order, focus after retry and dismissal, error association, contrast, explicit calendar dismissal and long text. Targeted activation is not proof of Tab order. Firefox, Safari, physical touch devices and screen readers were not exercised: the retained harness targets Chromium and emulates touch. This limits [NFR-06](#nfr-06) evidence to the selected criteria.

In a headed, shared-profile test, the first tab missed sign-out while the second switched to manager. Before the fix its next session check returned 200 and opened the manager queue. After the fix the same check returned 200 but the old tab [showed sign-in](./docs/evidence/qa20/role-change.png). Chromium reported the first page as visible even with the other tab in front, so this probe relied on periodic revalidation. The retained test separately dispatches a visibility event and checks that the manager can refresh. Same-role replacement discards previous user data. This is a local display safeguard, not token revocation: a full reload can restore the shared account. See [K3.8](#k3-8).

<a name="q20-api"></a>
#### Direct HTTP checks and diagnostics

With the six browser records still in place, the agent used separate HTTP clients for a guest, two employees and a manager. [65 redacted observations](./docs/evidence/qa20/api.txt) comprise six 200s, three 204s, nineteen 400s, six 401s, nineteen 403s, two 404s, one 405 and nine 409s. The unsupported HEAD had no business effect. Responses used `no-store`; error media types were `application/problem+json`. Both preflights returned 204 but only the exact frontend origin was granted credentialed access. Missing or incorrect headers and missing, null or mismatched origins returned 403 for login, submission and logout. The legitimate session survived denied logout. Valid logout returned 204 and the following read returned 401.

The agent checked missing and malformed input, owner, duration, status and version injection, invalid periods, reversed dates, calendar boundaries, insufficient leave, non-owners, wrong roles, final states and a stale version. Comparing five ordered table digests and three message IDs and bodies before and after this group found no change. The [browser security tests](./backend.tests/BrowserSecurityTests.cs) also cover unsafe routes. [JWT tests](./backend.tests/JwtBoundaryTests.cs) checked expiry at exactly one hour and rejected token substitution. The local cookie was host-only, HttpOnly, SameSite=Lax and scoped to `/api`; the [HTTPS test host](./backend.tests/ProductionTransportTests.cs) is separate from local HTTP.

On the corrected build the agent compared the cookie value in memory with four successful API response bodies, visited URLs, visible text, document cookies and both browser storage areas. It was absent. Reload retained access. Clearing the cookie and triggering revalidation produced a real 401, sign-in and no dashboard. Chromium also received 403 on a logout without the CSRF header and blocked the attempt from the alternate loopback hostname. The session survived both, but not valid sign-out.

**Natural expiry, original application `92a1157`.** The agent signed in as Employee 1 in a separate Chromium context at 10:25:01 Mauritius time. The clock was not overridden, no cookie was removed and the page stayed open. The initial cookie had about 3,599.31 seconds left. At 11:25:01, after **3,599.728 seconds** of observation, `GET /api/auth/me` returned 401. The dashboard was absent and the sign-in page explained that the session was no longer valid. This closes the gap in the [earlier browser audit](#final-frontend-coverage-audit). It measures the visible check, not the exact instant of server rejection. The corrected build repeated the controlled boundary and cleared-cookie checks, not a second hour-long wait.

Before the persistence exercise the corrected backend logged 14 submissions, 26 validation refusals, 15 conflicts, two rejected logins, eight SMTP acceptances and two delivery timeouts. Searches for the isolated credentials, token and header markers and synthetic rejection text found no matches. The [controlled error test](./backend.tests/SafeErrorTests.cs) verified a sanitised 500 and matching trace ID in the test host, not a deliberately broken live service. The [original startup diagnostics](#diagnostics-and-time-boundaries) and [seed-conflict tests](./backend.tests/PublicHolidaySchemaTests.cs) cover other failure paths. The example configuration is tracked; the local environment file is ignored. Three distinct stored password verifiers were observed without exporting them.

<a name="q20-persist"></a>
#### Database reconciliation and recovery

The agent used fresh synthetic credentials and separate Docker projects `leave20qa-2210` (13191/18191/18192) and `leave20final-2210` (13211/18211/18212). The second stack allowed the first browser session to age naturally. Each used an explicit environment file, replaced rather than appended loopback bindings, a separate network and separate database and inbox volumes. The frontend and API used localhost; Mailpit used 127.0.0.1. The agent checked resolved origins and published ports without printing credentials. Neither PostgreSQL nor SMTP was published. After the last observation for each project, the agent verified its Compose labels and resources before removing only the disposable stacks, their project images, networks, volumes and synthetic environment files. Final label checks found no containers, volumes or networks for either functional project or either [load project](#q20-performance). No development database or inbox was used.

The [independent SQL](./docs/evidence/qa20/check.sql) compares every employee/type/year with the expected allocation and subtracts only stored Pending and Approved charges. It also checks metadata, ownership, versions and inclusive overlaps, not just the aggregate total. Schema inspection found foreign keys, composite balance keys and checks for date order, period increments, decision fields, substantive reasons and positive versions. The application, not a schema exclusion constraint, serialises competing writers.

| Request and test data | Before → Pending → terminal (days remaining) | Result from API and independent SQL |
|---|---|---|
| `#7` Annual, 24–28 December 2026 | 22 → 20 → 20 | Approval kept the two-day reservation, excluding Christmas and the weekend. |
| `#8` Sick, 29 December AM | 15 → 14.5 → 15 | Rejection restored the half. |
| `#9` Annual, 30 December PM | 20 → 19.5 → 20 | Cancellation restored the half without a manager. |
| `#10` Annual, 5–8 March 2027 | 20.5 → 18.5 → 18.5 | Approval retained two weekdays. |
| `#11` Sick, 9–11 March | 15 → 13 → 15 | Rejection restored two days, not the provisional holiday. |
| `#12` Sick, 12 January | 15 → 14 → 15 | Cancellation restored the day on a previously released date. |
| `#13` Sick, 9–11 March | 15 → 13 → 13 | Approval reused `#11`'s dates after rejection. |
| `#14` Annual, 19–21 March | 18.5 → 17.5 → still Pending | A Sick request starting on the shared Sunday returned 409. |

Every repeated terminal call in this group returned 409. After the [offline decisions](#q20-mail), the [14 requests at the persistence checkpoint](./docs/evidence/qa20/requests.csv) comprised five Approved, five Rejected, three Cancelled and one Pending. Only decisions had manager 3 and UTC decision times. Pending was version 1; terminal rows were version 2. The [eight balances](./docs/evidence/qa20/balances.csv) reconciled to 148 allocated minus 8.5 active = 139.5 remaining, with zero mismatches, invalid requests or active overlaps.

The agent compared [SHA-256 observations](./docs/evidence/qa20/persistence.txt) after `restart`, `down` then `up -d`, and `up -d --force-recreate` on the same isolated project without removing volumes. The first five entries give the table, row count and digest of ordered PostgreSQL `row_to_json` lines. Subsequent entries give Mailpit ID, request ID and digest of the subject, recipients, text and HTML. Digests compare snapshots within this run, not across fresh seeds. Both recreations replaced all four containers. Nothing changed across the three comparisons. Fresh browser sign-ins showed [the owner's saved charge](./docs/evidence/qa20/recreated.png), one pending request and ten decisions including [the saved rejection](./docs/evidence/qa20/recreated-history.png). These checks do not establish recovery from loss of a volume.

After the [additional browser probes](#q20-journeys), SQL showed `#14` still Pending at version 1, `#15` Cancelled without decision fields and `#16` Approved by manager 3, both at version 2. The final 16 requests left 138.5 of 148 days available across eight balances (9.5 active). No discrepancy, invalid request or active overlap was found. The ninth message was for `#16`. These later writes are not part of the 14-row persistence comparison.

<a name="q20-races"></a>
#### Concurrency and failure injection

In addition to the full suite, `dotnet test backend.tests/Leave.Api.Tests.csproj --no-build -c Release --filter "FullyQualifiedName~ConcurrencyTests|FullyQualifiedName~DecisionEmailBoundaryTests|FullyQualifiedName~MailpitIntegrationTests"` passed 54 of 54. These are repeated cases, not extra tests. [Lock coordination](./backend.tests/LeaveLockTestData.cs) observes PostgreSQL waiters rather than assuming an arbitrary delay forces the desired order.

- [Submissions](./backend.tests/EmployeeLeaveConcurrencyTests.cs) and [balance races](./backend.tests/LeaveBalanceConcurrencyTests.cs) rechecked state after the employee lock. Equal halves and Morning versus FullDay conflicted. Opposite halves succeeded with capacity; the second was refused with only a half left. Suppressed or failed writes rolled back without retaining the lock.
- [Competing reviewers](./backend.tests/ManagerLeaveConcurrencyTests.cs) produced one 200 and one 409. Saved metadata and history agreed with the winner. [Cancellation races](./backend.tests/CancellationConcurrencyTests.cs) respected lock order; cancellation and rejection could not both restore the same charge. A database timeout was not treated as a stale review.
- [Upgrade tests](./backend.tests/LeaveBalanceUpgradeTests.cs) used historical consumption, preserved valid rows and refused inconsistent data. [History tests](./backend.tests/ManagerHistoryTests.cs) checked equal timestamps, descending ID tie-breaks, two managers and unchanged historical charges. No development data was upgraded.

<a name="q20-mail"></a>
#### Decision delivery and real outage

The agent stopped only the functional Mailpit service. With delivery offline the manager saw [approval of `#4`](./docs/evidence/qa20/offline-approved.png) and [rejection of `#5`](./docs/evidence/qa20/offline-rejected.png), not a business failure. Browser network timings were **1,022.07 and 1,044.04 ms** respectively, both HTTP 200. Both owners saw the decisions, including [the saved reason for `#5`](./docs/evidence/qa20/offline-owner.png). The API logged two unconfirmed timeouts. Seven existing captures remained seven after recovery; the next approval (`#13`) took the count to eight. Neither missed message appeared after restarts.

For each of the nine functional captures the agent checked one owner address, subject, saved charge, manager, Mauritius time, dashboard link, relevant period, trimmed plain text and escaped HTML where applicable. [Real SMTP tests](./backend.tests/MailpitIntegrationTests.cs) parsed both alternatives. [Notification tests](./backend.tests/LeaveDecisionNotificationTests.cs) preserved a historical one-day charge spanning three weekdays. During paused delivery an independent connection saw the restored balance and acquired the employee lock with `NOWAIT` before the response completed in the [boundary test](./backend.tests/DecisionEmailBoundaryTests.cs). These checks establish local acceptance only. A crash or lost acknowledgement can still lose mail; there is no automatic replay ([K12](#k12)).

<a name="q20-performance"></a>
#### Lightweight local performance

**[NFR-11](#nfr-11) — Pass.** On the corrected application, the agent measured 16.90 ms API p95 against 500 ms. Decision history had the highest median readiness time: 375.83 ms against 2,000 ms. The candidate approved the median of each view as the definition of typical loading. Page p95 and maxima are shown separately. This was a paced local workload, not a capacity test.

**Environment.** Windows 10 Pro, Ryzen 5 5500 (12 logical processors), 15.9 GiB usable RAM. Docker Desktop reported 12 CPUs and 7.70 GiB, Engine 29.10.1 and Compose 5.8.1. Production Next.js 16.5.3, .NET 10, PostgreSQL 18.7 and Mailpit 1.35.1 ran locally. Node 24.13.0 with Playwright 1.66.1 and Chromium 161.0.8219.4 generated traffic on the same machine. No dedicated hardware, external delivery or production network was measured.

**Reproduce.** Use a new empty project, an explicit environment file outside tracked source, and new independent synthetic values for `DEMO_ACCOUNT_PASSWORD`, `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY`. Set `POSTGRES_USER=qa20`, `POSTGRES_DB=perf`, `FRONTEND_ORIGIN=http://localhost:13201`, `NEXT_PUBLIC_API_BASE_URL=http://localhost:18201` and set `DECISION_EMAIL_ENABLED=true`. Ensure the shell does not override those values. Set `QA20_PASSWORD` in the test process to the same isolated demo password. Use the [browser prerequisites](#running-the-accessibility-regression) and [port override](./docs/evidence/qa20/performance.yaml). Check free ports, labels, project-specific volumes and resolved bindings before startup. Never print the complete resolved environment.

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

The [fixture](./docs/evidence/qa20/fixture.sql) uses the isolated demo verifier for additional synthetic accounts and inserts 125 requests per employee, on eligible dates. It neither disables constraints nor repairs existing history. Before the run SQL found eight employees, two managers, 32 matching balances and **1,000 requests** (64 Pending, 64 Approved, 440 Rejected, 432 Cancelled). No fixture date fell on a weekend or seeded holiday. The 20 new half days per employee use 1–28 October 2027 weekdays, so repeat before October 2027 or use an isolated historical clock. Use a new fixture for every run.

The [harness](./frontend/performance.mjs), retained in local commit `3d159b4`, signed in ten distinct users with independent cookie jars. A **60-second read-only warm-up** left all 1,000 rows intact. The measured run on `leave20perf-2211` lasted ten minutes from 10:49:19 to 10:59:19 Mauritius time. In each of 20 rounds the eight employees each issued 12 direct operations and the two managers each issued 27. All ten workers ran concurrently, with scheduled offsets, not ten continuously outstanding requests. Each round assigned eight distinct Pending records to two cancellations and six decisions. One employee and one manager also drove the browser in their own sessions. There were no extra authenticated users.

The direct timer includes client and loopback time through response body receipt, excluding JSON decoding and pacing. The aggregate is over individual direct samples, not an average of endpoint percentiles. Page times run from navigation through the relevant populated view, including the in-app click for the form or history. The form waits for the date control, bookings and holiday loading indicators to clear and for a balance to appear. These are usable-view checks, not paint metrics. Reported percentiles use nearest rank. All durations below are milliseconds.

| Operation (paths relative to `/api/`) | Samples | p50 | p95 | Maximum |
|---|---:|---:|---:|---:|
| All direct API calls | 3000 | 9.28 | 16.90 | 192.00 |
| GET employee/requests | 600 | 10.95 | 18.45 | 50.33 |
| GET employee/requests/{id} | 480 | 7.61 | 10.28 | 12.70 |
| GET employee/balances | 320 | 8.94 | 11.68 | 13.05 |
| GET employee/public-holidays | 320 | 7.55 | 9.95 | 11.81 |
| POST employee/requests | 160 | 15.20 | 20.91 | 75.66 |
| POST employee/requests/{id}/cancel | 40 | 13.85 | 32.66 | 97.51 |
| GET manager/requests/pending | 480 | 5.91 | 13.83 | 22.71 |
| GET manager/requests/history | 480 | 9.79 | 17.10 | 35.62 |
| POST manager/requests/{id}/approve | 60 | 14.24 | 20.25 | 192.00 |
| POST manager/requests/{id}/reject | 60 | 14.44 | 19.50 | 191.34 |
| View: employee requests | 30 | 117.75 | 136.97 | 182.40 |
| View: new request | 30 | 235.72 | 266.07 | 270.90 |
| View: manager queue | 30 | 200.64 | 232.62 | 294.94 |
| View: decision history | 30 | 375.83 | 451.94 | 451.94 |

**[Observed traffic](./docs/evidence/qa20/performance.txt).** In 600.006 seconds, 2,680 reads and 320 writes produced 2,840 HTTP 200s and 160 HTTP 201s (5.00 direct calls/s). There were zero expected business conflicts, unexpected HTTP errors or transport failures. The 120 page observations added 450 API responses, all 200, counted separately to avoid mixing browser and direct timings. The slowest approval and rejection took 192.00 and 191.34 ms, about nine times their p95s but below the API limit. No page sample exceeded 452 ms. No performance correction was needed.

**Independent reconciliation.** Each employee finished with 145 records, including 20 new Annual mornings and eight Pending requests. Each manager made 60 decisions. SQL found 1,160 requests: 64 Pending, 124 Approved, 500 Rejected and 472 Cancelled. Across all 32 balances the initial 592 allocated − 64 active = 528 remaining became 592 − 94 = 498. Both checks found zero balance discrepancies, invalid records or active overlaps. All 120 Mailpit captures matched distinct new decisions by request number, outcome and owner address.

The earlier run on `leave20perf-2210`, before [B28](#b28), provided a comparison: 3,000 direct requests, 9.45 ms median, 17.06 ms p95, 120 page observations, no errors or conflicts and 32 reconciled balances. It is not substituted for the post-fix run. Healthy SMTP latency includes the bounded attempt; the [separate outage timings](#q20-mail) are not part of the healthy workload. The unpaginated history response grows with decisions ([D60](#d60)); these results do not establish performance at larger volumes.

<a name="q20-scope"></a>
#### Exclusions

[D63](#d63) supersedes the original [editing proposal](#fr-11). No editor, edit transfer, edit validation or edit-versus-decision race was tested. Separate cancellation and submission are not atomic editing. [Employee-specific manager history](#idea-02) is not part of shared history.

<a name="q20-handover"></a>
#### Delivery and handover findings

On 22 December the agent inspected [the tracker](https://github.com/users/aspyring/projects/2) with GitHub CLI: 28 items, 22 Done, [#20](https://github.com/aspyring/leave/issues/20) In Progress and five Todo. The [initial image](#dated-evidence) lacks a confirmed capture date. The merged PRs include validation, but no explicit candidate self-review was found in the 19 descriptions, reviews or comments inspected. The live board is not a dated final snapshot. [QA31](#qa31) therefore fails the full traceability criterion.

[QA32](#qa32) fails the full readiness review: [defect reconciliation](https://github.com/aspyring/leave/issues/21), [final diagrams and README](https://github.com/aspyring/leave/issues/22), [candidate manual QA and AI record](https://github.com/aspyring/leave/issues/23), [unaided clean checkout](https://github.com/aspyring/leave/issues/24) and [submission evidence](https://github.com/aspyring/leave/issues/25) remain separate. The earlier clean-clone check was not repeated as a final submission exercise. The candidate has supplied [clock entries](./docs/evidence/log.csv) totalling 1,404.5 minutes (23 hours 24.5 minutes) across 17–21 December, with an estimated allocation to the effort phases below. This does not imply candidate manual review or completion of unexecuted work.

**Remaining candidate checks.** These are suggested manual checks on disposable data, not additional claims of work completed.

1. In separate employee and manager profiles, submit a full day and two complementary halves. Compare the reservations with the owner's list and the manager's queue. Approve, reject with a reason and cancel different requests. Compare the owner's details and balances with the API and [stored charges](./docs/evidence/qa20/check.sql).
2. Check that a second employee cannot access those requests. Leave one review open while the owner cancels. Confirm that the stale action requires a fresh review. Repeat the [role switch](#qa48) on this fix and check sign-out and expiry.
3. Navigate both roles by keyboard at desktop and tablet widths. Check visible focus, calendar dismissal, validation, status text and the Light, Dark and System choices.
4. Record the revision, observations, actual time and any discrepancy. Keep [completed candidate observations](#candidate-performed-manual-qa) distinct from this checklist and the [agent's runs](#qa20-final).

#### How to read the scenario register

**Earlier 22 December 2026 update:** see the [final frontend coverage audit](#final-frontend-coverage-audit) for scenario-level results, evidence sources, the [long-reason retest](#b27) and outstanding browser checks.

Use the [requirements](#39-requirements) for acceptance criteria and the [verification plan](#37-verification-plan) for the test approach. Execute applicable checks incrementally, then repeat the core workflow and affected scenarios in a final regression pass. Record the tested commit, environment, date, observed results and evidence. Rows marked [Agent regression](#mandatory-mvp-regression) describe the 2026-12-18 agent run, including automated tests that the agent reran. Conditional checks apply only where delivered; see the explicit exclusions. Historical evidence remains below the matrix.

**Result definitions:** Pass = observed behaviour matches the expected result; Fail = observed behaviour differs; Not tested = not executed. If a feature is deferred, retain Not tested for its unexecuted scenarios, state why in the observation column and link the scope decision in [3.8](#38-changes-to-the-plan). For a mixed mandatory/optional scenario, record individual sub-check results and explicitly identify unexecuted optional checks; never imply that a deferred check passed. Manual QA is mandatory even if the automated suite passes.

**How to read the matrix.** Read the procedure as instructions. Only the observation column describes what was completed. **Partial** is the historical label for a scenario with outstanding checks; it does not change the three result definitions above. A **Pass** for delivered behaviour does not cover a deferred sub-check.

The agent’s [automated tests](#automated-regression-tests), [browser automation](#browser-automation), [direct API and database checks](#direct-api-and-database-checks) and [diagnostics](#diagnostics-and-time-boundaries) used different methods. Direct HTTP checks exercise the API without the UI; they are not candidate sign-off. Only the explicitly labelled [candidate checks](#candidate-performed-manual-qa) are attributed to the candidate. Numbers in code formatting, such as `#1`, in observations refer to local test records, not GitHub issues.

[Submission and access](#submission-decisions-and-access) · [Persistence and rules](#persistence-identity-and-leave-rules) · [Optional features](#balances-holidays-edits-and-half-days) · [Setup and delivery](#setup-concurrency-and-delivery-evidence) · [Security and dates](#session-security-dates-and-consistency) · [Build and usability](#build-design-and-user-experience)

### Submission, decisions and access

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa1"></a>QA1 · **Pass**<br>Employee submits a valid request | Sign in as Employee 1 and submit a valid future request.<br>**Expected:** The request is saved as Pending and appears in the employee’s list. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: the first employee saved Morning `#1` and full days `#2`–`#4` as Pending. The list and the reservations agreed.<br><br>**Earlier (Pass):** Employee 1 saved Annual `#1` and Sick `#2`. Both appeared as Pending.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa2"></a>QA2 · **Pass**<br>Manager approves a pending request | Sign in as manager; approve the request; sign out and sign in as its owner.<br>**Expected:** The decision is saved as Approved and remains visible to the owner after signing in again. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: `#1` remained Approved after a fresh sign-in. The original 0.5 charge was not taken twice.<br><br>**Earlier (Pass):** After signing back in, the owner saw Approved for `#1`. The manager ID (3) and local decision time matched the database.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa3"></a>QA3 · **Pass**<br>Manager rejects a pending request | Reject a second pending request with a reason; sign in as its owner.<br>**Expected:** The Rejected status and reason are saved and visible to the employee. | [22 Dec · Browser](#q20-journeys): Browser and SQL: `#2` was Rejected. Its owner saw the complete trimmed 1,215-character reason after signing in again.<br><br>**Earlier (Pass):** After signing back in, the owner saw Rejected for `#2`. The trimmed reason matched the database.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa4"></a>QA4 · **Pass**<br>Employee tries to approve or reject (direct API call) | Call the decision endpoint with an employee session cookie and valid CSRF Origin/header.<br>**Expected:** The API refuses access and leaves the status unchanged. | [22 Dec · HTTP](#q20-api): Direct API: employee approval and rejection both returned 403. Request `#4` remained Pending.<br><br>**Earlier (Pass):** The API returned 403 for both approval and rejection attempts by an employee.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa5"></a>QA5 · **Pass**<br>Employee reads another employee's request (direct API call) | Use Employee 2 session cookie to retrieve Employee 1 request.<br>**Expected:** The API returns Forbidden or Not Found without disclosing any request data. | [22 Dec · HTTP](#q20-api): Direct API: Employee 2 received 404 when reading or cancelling `#4`. Neither response disclosed it.<br><br>**Earlier (Pass):** Employee 2 initially saw an empty list. The API returned 404 for Employee 1’s request.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa6"></a>QA6 · **Pass**<br>Call a protected endpoint without signing in | Open a protected browser route and call a protected API endpoint without a session or token.<br>**Expected:** Browser returns to login without exposing protected data; API returns 401 (authentication required). | [22 Dec · HTTP](#q20-api): Browser and API: guests reached sign-in on both routes. Anonymous employee, queue and history reads returned 401.<br><br>**Earlier (Pass):** Both dashboards redirected guests to login. Anonymous API reads returned 401.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa7"></a>QA7 · **Pass**<br>Invalid input (end before start, missing fields) | Submit missing fields and an end date before the start date.<br>**Expected:** The UI explains the problem and the API rejects the submission. | [22 Dec · HTTP](#q20-api): Browser and API: blank submission focused type. The picker normalises reversed clicks; missing fields and reversed JSON bounds returned 400.<br><br>**Earlier (Pass):** The form identified missing fields and reversed dates. The API returned 400 in both cases.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa8"></a>QA8 · **Pass**<br>Decide a request that is already decided | Attempt a second decision on an approved or rejected request.<br>**Expected:** The second decision is blocked and the status remains unchanged. | [22 Dec · HTTP](#q20-api): API and SQL: repeating terminal actions returned 409. Versions, balances and message counts did not change.<br><br>**Earlier (Pass):** A second approval of `#9` returned 409. The automated tests for final states passed.<br>[Agent regression](#mandatory-mvp-regression) |

### Persistence, identity and leave rules

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa9"></a>QA9 · **Pass**<br>Restart containers without deleting volumes | Run `docker compose down` and then `docker compose up` without deleting volumes. Compare the records before and after.<br>**Expected:** The users and requests are still present. | [22 Dec · Records](#q20-persist): SQL, Mailpit and browser: all three recovery operations preserved the records. Both roles could read them after recreation.<br><br>**Earlier (Pass):** **Agent:** Full-row checksums matched for all seven requests, users and leave types before and after restarting with the same volume. **Candidate:** Requests and decision details were unchanged after restart and recreation. Both roles still worked and the pending queue remained correct.<br>[Agent MVP regression](#mandatory-mvp-regression); [candidate persistence check](#candidate-manual-qa--data-persistence)<br>[Later balance checks](#leave-balance-verification) |
| <a name="qa10"></a>QA10 · **Pass**<br>Authentication | With no existing session, open the login page and submit valid credentials for each seeded role; sign out between attempts. Try incorrect credentials and call a protected endpoint with invalid or expired JWT cookies.<br>**Expected:** Login is available to guests; valid credentials establish the correct role and dashboard; incorrect credentials leave the user unauthenticated; invalid or expired tokens do not grant protected access. | [22 Dec · Browser](#q20-journeys): Browser and tests: a wrong password gave generic feedback. Both employees and the manager signed in. Invalid and expired cookies were denied.<br><br>**Earlier (Pass):** The agent checked guest access, incorrect credentials, both roles and sign-out. Tests with invalid and expired JWTs passed.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa11"></a>QA11 · **Pass**<br>Manager submits leave | Call the employee submission endpoint with a manager session cookie and valid CSRF Origin/header.<br>**Expected:** Access is denied; no request is stored. | [22 Dec · HTTP](#q20-api): Direct API and SQL: manager submission returned 403. No row was added.<br><br>**Earlier (Pass):** The manager’s POST returned 403 despite valid security headers. No request was created.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa12"></a>QA12 · **Pass**<br>Manager queue and history | Create requests as both employees; review as manager; decide one.<br>**Expected:** Both pending requests are visible; the decided request leaves the queue and, if history is delivered, appears there. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: the queue returned `#4` then `#5`. History returned `#6`, `#2`, `#1`. Outcome filters showed one approval and two rejections.<br><br>**Earlier (Pass):** The manager saw `#7` and `#8` from different employees. Approving `#8` left only `#7`. History was deferred.<br>[Agent regression](#mandatory-mvp-regression). 21 December: [#47](https://github.com/aspyring/leave/issues/47) completed the [history checks](#manager-history-verification). |
| <a name="qa13"></a>QA13 · **Pass**<br>Rejection reason | Attempt rejection with missing, empty and whitespace-only reasons.<br>**Expected:** API rejects each attempt; request remains Pending. | [22 Dec · HTTP](#q20-api): Browser and API: blank feedback returned focus to the reason. Missing, empty and whitespace-only reasons returned 400 without changing `#4`.<br><br>**Earlier (Pass):** Missing, empty and whitespace-only reasons returned 400. The UI also blocked whitespace. The automated tests checked that the request remained Pending.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa14"></a>QA14 · **Pass**<br>Decision metadata | Approve and reject separate requests; inspect persisted data.<br>**Expected:** Correct manager identity and timestamp are stored for each decision. | [22 Dec · Records](#q20-persist): Browser and SQL: manager 3 decided `#1` at 06:44 UTC and `#5` at 06:47 UTC. The views showed 10:44 and 10:47 in Mauritius.<br><br>**Earlier (Pass):** The stored manager ID (3), UTC times and reasons matched both outcomes in the browser.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa15"></a>QA15 · **Pass**<br>Cancellation and ownership | Cancel own pending request; attempt cancellation by another employee and after a decision.<br>**Expected:** Only the owner of a pending request succeeds; terminal state remains unchanged. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: the owner cancelled `#3`. Foreign cancellation returned 404 and terminal attempts returned 409.<br><br>**Earlier (Pass):** The owner cancelled `#3`. Cancelling another employee’s request returned 404. Cancelling an Approved request returned 409. Tests confirmed that final states could not be changed.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa16"></a>QA16 · **Pass**<br>Past dates | Submit a request starting before the current application date.<br>**Expected:** Request is rejected without persistence. | [22 Dec · HTTP](#q20-api): Browser and API: yesterday was disabled. A 21 December start returned 400 on 22 December. No reservation was made.<br><br>**Earlier (Pass):** The form blocked the past date. The API returned 400 without adding a row.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa17"></a>QA17 · **Pass**<br>Overlaps | Submit overlapping pending and approved requests, including Friday–Sunday followed by Sunday–Monday (use working Friday and Monday); repeat against rejected/cancelled requests. See [QA25](#qa25) for half-day exceptions.<br>**Expected:** Active inclusive calendar-range overlaps are blocked even when only Sunday intersects; terminal rejected/cancelled requests do not block valid submissions. | [22 Dec · HTTP](#q20-api): API and tests: Approved `#1` and Pending `#4` blocked overlaps. A shared Sunday with `#14` returned 409. The dates of `#3` and `#11` were reusable.<br><br>**Earlier (Pass):** The browser blocked active overlaps and allowed reuse of cancelled dates. Automated tests covered a shared Sunday and both active and both inactive states. Half days were not tested.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa18"></a>QA18 · **Pass**<br>Weekend calculation | Submit a Friday–Monday range without weekday holidays.<br>**Expected:** Two working days are calculated consistently by API and UI. | [22 Dec · Records](#q20-persist): API, browser and SQL: `#10` saved 5–8 March as two days. The earlier browser preview remains in the [weekend check](#issue-18-working-day-consistency).<br><br>**Earlier (Pass):** For Annual leave on 5–8 March 2027, the preview, saved views, API and database all showed two days.<br>[Agent regression](#mandatory-mvp-regression) |

### Balances, holidays, edits and half days

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa19"></a>QA19 · **Pass**<br>Balance lifecycle | Inspect both seeded balances; submit, approve, reject and cancel separate requests; exceed available balance.<br>**Expected:** Correct type is reserved; approval does not deduct again; rejection/cancellation restores once; excess is rejected. | [22 Dec · Records](#q20-persist): Browser, API, SQL and tests: both categories reserved on submission. Approval retained the charge; rejection and cancellation restored it. Exact spend passed and excess returned 400.<br><br>**Earlier (Pass):** The agent verified both leave types, exact and excessive submissions and one-time restoration. [Balance evidence](#leave-balance-verification).<br>**Earlier MVP:** [FR-08](#fr-08) was deferred. No balance was available to test ([#17](https://github.com/aspyring/leave/issues/17)).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa20"></a>QA20 · **Pass**<br>Concurrent balance changes | Submit competing requests whose total exceeds the remaining balance; repeat restoration attempt.<br>**Expected:** No overspending or duplicate restoration; persisted balance is consistent. | [22 Dec · Tests](#q20-races): PostgreSQL tests: competing requests could not spend the last two days twice. Competing releases returned the original half once.<br><br>**Earlier (Pass):** The agent verified competing reservations and restoration in both lock orders. [Balance evidence](#leave-balance-verification).<br>**Earlier MVP:** There were no balance operations to run concurrently ([#17](https://github.com/aspyring/leave/issues/17)).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa21"></a>QA21 · **Pass**<br>Public holiday | Use a range containing a seeded weekday holiday in each of 2026 and 2027; compare the seeded dates with the verified official source.<br>**Expected:** Holiday is excluded from the working-day total. | [22 Dec · Records](#q20-persist): SQL and API: 15 dates in 2026 and 16 in 2027. Christmas and provisional Eid each reduced a saved range to two days. The [published-source comparison](#public-holiday-verification) is historical.<br><br>**Earlier (Pass):** Originally deferred. On 21 December 2026 the [holiday checks](#public-holiday-verification) verified both years against the notices and saved charges. |
| <a name="qa22"></a>QA22 · **Pass**<br>Unsupported holiday year | Submit requests in 2025 and 2028 (use a controlled clock where needed).<br>**Expected:** The API rejects both requests with clear feedback. | [22 Dec · HTTP](#q20-api): Controlled API tests rejected 2025 and 2028. A direct 2028 Saturday also returned 400. The live picker only offers supported years.<br><br>**Earlier (Pass):** Originally deferred. On 21 December 2026 the [holiday checks](#public-holiday-verification) verified both unsupported years with a controlled clock. |
| <a name="qa23"></a>QA23 · **Not Tested**<br>Pending edits | Edit own pending request dates/type; attempt edit of another owner or terminal request.<br>**Expected:** Only valid owner edits succeed; any reservation is adjusted correctly. | [22 Dec · Scope](#q20-scope): Not Tested. There is no pending editor under [D63](#d63), so neither edits nor transfer of reservations can be exercised.<br><br>**Earlier (Not tested):** [FR-11](#fr-11) was originally deferred and then descoped on 22 December ([D63](#d63)). Employees cannot edit requests.<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa24"></a>QA24 · **Pass** (stale decision only)<br>Invalid or stale edit | Submit an invalid edit; if editing is delivered, race an edit against a decision using stale request details.<br>**Expected:** An invalid edit leaves all stored data unchanged. A stale decision returns HTTP 409, leaves the request unchanged and prompts a fresh review. | [22 Dec · Tests](#q20-races): Stale decision: **Pass**. The browser required a new review after cancellation and the API returned 409 for a changed version. Invalid edits and edit races: **Not Tested** under [D63](#d63).<br><br>**Earlier (Partial):** The stale-decision tests passed and the browser recovered after cancellation. Following [D63](#d63), neither editing nor an edit competing with a decision was tested ([FR-11](#fr-11)).<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa25"></a>QA25 · **Pass**<br>Half days | Submit AM and PM on one working date; duplicate AM; overlap a full day; try a multi-date or non-working-day half day.<br>**Expected:** Valid halves count as 0.5; invalid combinations are blocked. | [22 Dec · Browser](#q20-journeys): Browser, SQL and tests: Annual AM and Sick PM on 8 January each saved 0.5. Both together blocked the day. Duplicate, multi-date and non-working halves failed.<br><br>**Earlier (Pass):** Originally deferred. On 21 December 2026 the [period matrix, API and browser checks](#half-day-verification) verified [FR-12](#fr-12).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |

### Setup, concurrency and delivery evidence

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa26"></a>QA26 · **Pass**<br>Clean checkout | Clone into a new directory and follow setup instructions exactly; inspect Compose port bindings and database exposure.<br>**Expected:** All services start; migrations, seed accounts and documented URLs work; only frontend/API loopback ports are published and PostgreSQL has no host port. | [22 Dec · Records](#q20-persist): Retained [clean-clone evidence](#clean-checkout-verification). Fresh isolated builds verified startup, private PostgreSQL and loopback bindings including the additional Mailpit UI approved in [D57](#d57). Final unaided setup remains [#24](https://github.com/aspyring/leave/issues/24).<br><br>**Earlier (Pass):** The agent verified a clean local clone, default URLs, loopback bindings, private database, migrations and three successful sign-ins.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa27"></a>QA27 · **Pass**<br>Repeatable seed | Restart or rerun the documented non-destructive seed process.<br>**Expected:** No duplicate accounts or overwritten existing requests/balances. | [22 Dec · Records](#q20-persist): Independent SQL: all three users, two leave types, 31 holidays, 14 requests and eight balances survived repeated startup unchanged.<br><br>**Earlier (Pass):** User, leave type and request checksums were unchanged after restart. Balances were not implemented.<br>[Agent regression](#mandatory-mvp-regression)<br>[Later balance checks](#leave-balance-verification) |
| <a name="qa28"></a>QA28 · **Pass**<br>Credential and configuration review | Inspect password persistence, example configuration and tracked files.<br>**Expected:** Passwords are hashed; no real credentials or secrets are tracked. | [22 Dec · HTTP](#q20-api): Review and SQL: three distinct password verifiers, ignored local environment file, tracked example and no exposed secret identified in reviewed changes.<br><br>**Earlier (Pass):** The review covered PasswordHasher and hash upgrades, distinct stored employee hashes, the tracked example and the ignored local configuration. No real credential was identified in the files reviewed.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa29"></a>QA29 · **Pass**<br>Concurrent decisions | Send competing approval and rejection calls for one pending request.<br>**Expected:** Only one succeeds; the competing stale decision returns HTTP 409; decision metadata and any balance remain consistent. | [22 Dec · Tests](#q20-races): Two authenticated reviewers: one 200 and one 409. Only the winner supplied saved metadata and a notification attempt.<br><br>**Earlier (Pass):** Approval returned 200 and rejection returned 409. Only one decision was stored, at version 2. The coordinated two-reviewer test passed.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa30"></a>QA30 · **Pass**<br>Usability and accessibility | Use keyboard for both roles; exercise loading, empty lists, invalid input and API failure.<br>**Expected:** Controls remain accessible and feedback explains the state and next action. | [22 Dec · Browser](#q20-journeys): Browser: both roles traversed controls by keyboard. Loading, empty, invalid, retry and confirmed states remained distinct.<br><br>**Earlier (Pass):** The agent used the keyboard and observed loading, empty lists, validation and a queue failure. Refresh restored the queue.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa31"></a>QA31 · **Fail**<br>Delivery traceability | Inspect tracker snapshots, task dependencies, task completion checks, commits and merged PR.<br>**Expected:** Required history and validation evidence are accessible. | [22 Dec · Review](#q20-handover): Review failed the full evidence criterion. The board and merge history exist, but dated board evidence and explicit candidate self-review are incomplete.<br><br>**Earlier (Partial):** The agent inspected the board, dependencies, initial image, commits and pull request validation. The capture date, progress and final board evidence and explicit self-review were incomplete.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa32"></a>QA32 · **Fail**<br>Handover review | Review README against the [submission readiness](#submission-readiness) checklist, final regression results, defects, retests, actual effort, AI record and evidence.<br>**Expected:** Required sections are complete; claims match observations and links resolve. | [22 Dec · Review](#q20-handover): The clock log supplied in [docs/evidence/log.csv](./docs/evidence/log.csv) records 1,404.5 minutes (23 hours 24.5 minutes) across 17–21 December. The README now includes an explicitly estimated phase allocation; the source log does not time individual activities within mixed sessions. Handover remains incomplete because candidate manual QA, final diagrams and README reconciliation, the unaided clean checkout and submission evidence remain open. These are not application failures.<br><br>**Earlier (Partial):** The agent reviewed the checklist. Candidate QA, the time log, final diagrams, placeholders, evidence and the final link review remained open at that point. The log is now recorded and allocated, but the remaining checklist criteria are not complete.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa33"></a>QA33 · **Pass**<br>Automated API integration checks (Should) | Run the documented xUnit/WebApplicationFactory suite against isolated PostgreSQL Testcontainers fixtures; record the command, commit, test counts and outcomes, including concurrent operations.<br>**Expected:** Applicable high-risk checks in [3.7](#automated-api-integration-tests) pass; any failed, deferred or omitted checks are disclosed. Manual QA is recorded separately. | [22 Dec · Build](#q20-build): Automated: the complete Release suite passed 248 tests with no failures or skips. A focused repeat passed 54, not 54 additional tests.<br><br>**Earlier (Pass):** At [74b97ea](https://github.com/aspyring/leave/commit/74b97ea) the Release suite recorded 159 passes, 0 failures and 0 skips, including competing PostgreSQL operations and rollback. Optional rules were deferred.<br>[Agent regression](#mandatory-mvp-regression) |

### Session security, dates and consistency

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa34"></a>QA34 · **Pass**<br>Session lifecycle and cookie policy | Check sign-in, cookie flags, expiry, sign-out and storage using the [session procedure](#session-procedure).<br>**Expected:** Only the API manages the session. A reload retains a valid session, and an expired or cleared session requires sign-in. The JWT must not be exposed. | [22 Dec · HTTP](#q20-api): Browser and API: reload retained identity. Logout cleared access. Cookie attributes and controlled one-hour expiry passed. A [natural browser check](#q20-api) on the baseline returned 401 after 3,599.728 seconds.<br><br>**Earlier (Pass):** Local cookie and storage checks, direct login, expiry, logout, cache prevention and HTTPS test-host checks passed. No deployed site was tested.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa35"></a>QA35 · **Pass**<br>Credentialed CORS and CSRF | Follow the [origin and header procedure](#origin-and-header-procedure) through the browser and direct API calls.<br>**Expected:** Only trusted, correctly formed changes succeed. Invalid unsafe requests return 403 without changing state. | [22 Dec · HTTP](#q20-api): Browser and API: credentialed preflight allowed only the trusted origin. Invalid unsafe calls returned 403 and the stored state was identical.<br><br>**Earlier (Pass):** The API accepted the configured origin during preflight and allowed valid changes with the required header. Invalid origin or header combinations were rejected without changing the data. GET and the unsupported HEAD request left the list unchanged. Automated tests covered all write paths.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa36"></a>QA36 · **Pass**<br>Zero working days | Submit a weekend-only range; if holidays are delivered, submit a holiday-only range.<br>**Expected:** API rejects each request; no request or balance change is persisted. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: holiday-only and weekend-only requests had no working days. Both returned 400 without an insertion or balance change.<br><br>**Earlier (Pass):** The browser and API rejected weekend-only dates without saving a request. The initially deferred holiday-only case [passed on 21 December 2026](#public-holiday-verification).<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa37"></a>QA37 · **Pass**<br>Cross-year request | Submit a range from December 2026 to January 2027 using a controlled date before the start; repeat for an edit if delivered.<br>**Expected:** Clear rejection; no request or balance change is persisted. | [22 Dec · Browser](#q20-journeys): Browser and API: 31 December–4 January produced same-year guidance and a direct 400. Editing is excluded under [D63](#d63).<br><br>**Earlier (Pass):** Both the controlled backend test and the direct December 2026 to January 2027 submission rejected the range without saving it. Editing was deferred.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa38"></a>QA38 · **Pass**<br>Yearly balance isolation | With balances delivered, inspect both years and types; submit, approve, reject and cancel requests in each year; rerun seeding. If editing is delivered, move a pending request to another supported year and test insufficient destination balance.<br>**Expected:** Only the relevant allocation changes; no carry-over or duplicate seed; a valid edit transfers the reservation atomically and an invalid edit leaves both allocations unchanged. | [22 Dec · Records](#q20-persist): SQL and tests: 2026 and 2027 transitions affected only the matching type and year. No carry-over or reseed drift. Edit transfers were not tested under [D63](#d63).<br><br>**Earlier (Pass):** The agent verified both types and years through decisions, cancellation and restart. Editing is not delivered. [Balance evidence](#leave-balance-verification).<br>**Earlier MVP:** Yearly allocations were not implemented ([#17](https://github.com/aspyring/leave/issues/17)).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa49"></a>QA49 · **Pass**<br>Existing MVP balance initialisation and reconciliation | Upgrade a dummy MVP database with mixed statuses. Restart with missing, inconsistent, unsupported and excessive records.<br>**Expected:** Preserve history, count active durations once, create missing rows and report conflicts without silent repair. | [22 Dec · Tests](#q20-races): PostgreSQL upgrade tests preserved history, initialised missing consumption once and reported conflicts rather than silently repairing them.<br><br>**Earlier (Pass):** The agent verified six [upgrade cases](./backend.tests/LeaveBalanceUpgradeTests.cs) and [concurrent initialisation](./backend.tests/LeaveBalanceConcurrencyTests.cs). The normal database was not inspected or upgraded. |
| <a name="qa39"></a>QA39 · **Pass**<br>Concurrent overlapping requests | Submit simultaneous overlapping requests for the same employee using different leave types; inspect database state.<br>**Expected:** At most one succeeds; no active overlap or partial balance update is persisted. | [22 Dec · Tests](#q20-races): PostgreSQL tests: after waiting, the second writer rechecked overlap. Different types did not permit conflicting active reservations.<br><br>**Earlier (Pass):** For different leave types on 5 April, one call returned 201 and the other 409. Only one active row remained. Coordinated submission tests passed. Balances were not implemented.<br>[Agent regression](#mandatory-mvp-regression)<br>[Later balance checks](#leave-balance-verification) |
| <a name="qa40"></a>QA40 · **Pass**<br>Mauritius date boundary and timestamp display | Freeze the clock at 20:30 UTC (00:30 next day in Mauritius); submit requests for the previous and current Mauritius dates using working-day fixtures; inspect stored dates and decision timestamps.<br>**Expected:** Previous local date is rejected; valid current local date is accepted; leave dates remain unchanged, timestamps persist in UTC and display in Mauritius time. | [22 Dec · Browser](#q20-journeys): Browser and controlled API tests: the mounted form rejected yesterday at 20:00 UTC. Date-only values and UTC+4 decision times agreed with SQL.<br><br>**Earlier (Pass):** With separate controlled clocks, the API and UI rejected 5 April and accepted 6 April. The stored date was unchanged. The UI displayed the UTC decision time at UTC+4.<br>[Agent regression](#mandatory-mvp-regression) |

### Build, design and user experience

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa41"></a>QA41 · **Pass**<br>Version pinning and strict TypeScript | Inspect manifests, lockfiles, Docker image tags and TypeScript configuration; record runtime versions; run frontend type check and frontend/backend builds.<br>**Expected:** Compatible confirmed major versions are used; exact versions are recorded and pinned; no floating latest tags; strict type checking and builds succeed. | [22 Dec · Build](#q20-build): Review and builds: the pinned SDK, lockfiles, strict type checks, Release builds and production images passed.<br><br>**Earlier (Pass):** The agent reviewed lockfiles, strict TypeScript, .NET SDK 10.0.404 on the host and 10.0.405 in the image, ASP.NET runtime 10.0.16, PostgreSQL 18.7, Node.js 24.13.0, Next.js 16.5.3, React 19.3.1 and TypeScript 5.9.3. Builds and checks passed.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa42"></a>QA42 · **Pass**<br>Layered backend review | Follow the [backend review procedure](#backend-review-procedure).<br>**Expected:** The API owns access and business rules. The browser calls it directly. | [22 Dec · Build](#q20-build): Source and browser: credentialed calls went directly to the API. The balance service participated in the request transaction and notification followed disposal.<br><br>**Earlier (Pass):** The agent traced the three workflow controllers, role checks, DTO mapping, shared transactional service, pure calculator, request-scoped EF Core context and direct browser calls. The optional balance helper was absent.<br>[Agent regression](#mandatory-mvp-regression)<br>[Later balance checks](#leave-balance-verification) |
| <a name="qa43"></a>QA43 · **Pass**<br>Lightweight performance (Should) | Warm up local Compose; seed 1,000 dummy requests; exercise representative API reads and writes with 10 concurrent authenticated users; time representative page loads. Record machine, workload, tool, sample count and timings.<br>**Expected:** API p95 at or below 500 ms; typical page loading within 2 seconds; no unexpected server errors. | [22 Dec · Load](#q20-performance): Measured ten-user run: 3,000 direct requests at 9.28 ms median and 16.90 ms p95. The slowest median across four views was 375.83 ms. No unexpected errors or business conflicts occurred.<br><br>**Earlier (Not tested):** The planned workload was deferred ([D27](#d27)). Regression timings do not establish application performance.<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa44"></a>QA44 · **Pass**<br>Selected accessibility and responsive criteria | Inspect desktop/tablet layouts, keyboard traversal, visible focus, associated labels, contrast, text status indicators, error association and dialog focus.<br>**Expected:** Selected criteria in [NFR-06](#nfr-06) are met; no claim of full WCAG compliance. | [22 Dec · Browser](#q20-journeys): Chromium: 48 scans had no reported violations. All 288 width samples passed. The selected checks do not certify WCAG compliance.<br><br>**Earlier (Pass):** Earlier, the agent sampled keyboard navigation, layouts, focus outlines, error associations, dialogs, contrast and axe results. The earlier check was partial. On 22 December the agent completed the [selected matrix](#frontend-accessibility-verification) in both themes.<br>[Agent regression](#mandatory-mvp-regression) The [colour follow-up](#colour-and-calendar-follow-up) repeated the browser matrix. |
| <a name="qa45"></a>QA45 · **Pass**<br>Error contract and safe logging | Exercise invalid input, unauthenticated/forbidden access, absent resource, stale state and controlled unexpected error; inspect Docker logs and exercise relevant startup and failure events.<br>**Expected:** Appropriate 400/401/403/404/409/500 responses using ProblemDetails where applicable; actionable UI feedback, correlated structured logs, no exposed stack traces, credentials, JWTs or sensitive leave reasons. | [22 Dec · HTTP](#q20-api): Direct API, logs and test host: ProblemDetails, safe correlated 500 handling and recovery passed. No sample secret or synthetic reason was found in the inspected logs.<br><br>**Earlier (Pass):** The agent verified ProblemDetails for 400, 401, 403, 404, 409 and 500, startup failure, matching log entries, manager recovery and safe error handling.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa46"></a>QA46 · **Pass**<br>Role-specific navigation and focused views | Sign in as both roles; inspect default dashboard and links; visit the other role's protected route; check optional screens only when delivered.<br>**Expected:** Each role lands on its permitted dashboard with shared layout and relevant actions; forbidden routes cannot reveal protected data; optional screens match delivered scope. | [22 Dec · Browser](#q20-journeys): Browser: both wrong-role routes returned to the authorised dashboard. Shared decision history was read-only and personal filters stayed local.<br><br>**Earlier (Pass):** Each role returned to its own dashboard when visiting the other role’s route. No optional links appeared.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa47"></a>QA47 · **Pass**<br>Action feedback and confirmation | Exercise valid and invalid submission, edit if delivered, approve, reject and cancel; dismiss then confirm each terminal dialog; simulate slow response, API failure, stale version and session expiry.<br>**Expected:** Field errors and persistent failures are actionable; success toast and refreshed data match persistence; pending mutation controls prevent duplicate clicks; dismissing confirmations causes no mutation; conflict prompts review again; expiry explains reauthentication. | [22 Dec · Browser](#q20-journeys): Browser: dismissal, delayed reads, stale confirmation, interrupted submission and a lost committed rejection gave distinct feedback. Editing was excluded under [D63](#d63).<br><br>**Earlier (Pass):** The agent dismissed and then confirmed all three final actions. The checks included delayed submission, stale approval, an API outage and browser session expiry. Editing was deferred.<br>[Agent regression](#mandatory-mvp-regression) |
| <a name="qa48"></a>QA48 · **Pass**<br>Same-profile multi-tab authentication | Sign in as an employee in one tab. In another tab in the same browser profile, sign out and sign in as a manager, then return to the original tab.<br>**Expected:** The previous employee dashboard is no longer visible and the login page is displayed. | [22 Dec · Browser](#q20-journeys): Browser: a fresh role switch initially opened the other dashboard. After [B28](#b28), sign-in replaced the old form and the other tab retained manager access.<br><br>**Earlier (Pass):** **Candidate:** the original tab showed the login page, with no stale employee dashboard visible. Direct API authorisation was not exercised in this check.<br>[Candidate multi-tab check](#candidate-manual-qa--multi-tab-authentication) |

#### Decision notification scenarios

| Scenario | Procedure and expectation | Agent results, 22 December and earlier |
|---|---|---|
| <a name="qa50"></a>QA50 · **Pass** | Approve reserved leave. Only the owner should receive one local capture with manager details, no reason and no further deduction. | [22 Dec · Delivery](#q20-mail): Browser, SQL and Mailpit: `#1` sent one Morning approval to Employee 1, with no further deduction.<br><br>**Earlier (Pass):** [Approval](./docs/evidence/decision-email-approved.png) and [database check](#decision-email-verification). |
| <a name="qa51"></a>QA51 · **Pass** | Reject leave with a reason. Compare the trimmed text, encoded HTML and restored reservation. | [22 Dec · Delivery](#q20-mail): SQL and Mailpit: `#8` returned 0.5 Sick day. Plain text preserved the trimmed reason; HTML encoded its delimiters.<br><br>**Earlier (Pass):** [Rejection](./docs/evidence/decision-email-rejected.png), [employee view](./docs/evidence/decision-email-employee.png) and [encoding tests](./backend.tests/LeaveDecisionEmailTemplateTests.cs). |
| <a name="qa52"></a>QA52 · **Pass** | Check full and half days, both periods, a historical charge and a UTC instant crossing local midnight. | [22 Dec · Delivery](#q20-mail): API, Mailpit and tests: both periods, full days, historical charges and the controlled UTC date boundary passed.<br><br>**Earlier (Pass):** [Template tests](./backend.tests/LeaveDecisionEmailTemplateTests.cs) and [saved duration tests](./backend.tests/LeaveDecisionNotificationTests.cs) matched the original charge and Mauritius date. |
| <a name="qa53"></a>QA53 · **Pass** | Race decisions and cancellation, then exercise stale, duplicate, denied and rolled-back writes. Only a winning decision may notify. | [22 Dec · Tests](#q20-races): Tests and inbox: only a committed decision could notify. Denials, cancellations, stale retries and rolled-back operations generated no additional capture.<br><br>**Earlier (Pass):** [Manager races](./backend.tests/ManagerLeaveConcurrencyTests.cs), [cancellation](./backend.tests/CancellationConcurrencyTests.cs), [balance faults](./backend.tests/LeaveBalanceConcurrencyTests.cs) and [API denials](./backend.tests/LeaveDecisionNotificationTests.cs) produced the expected counts. |
| <a name="qa54"></a>QA54 · **Pass** | Pause delivery, lock the employee independently, disconnect the client and exercise disabled capture, lookup failure, timeout and SMTP failure. Expect a committed decision without replay. | [22 Dec · Delivery](#q20-mail): Browser, SQL and tests: both offline decisions returned 200 with success feedback. The lock was free during delivery and neither message replayed.<br><br>**Earlier (Pass):** [Boundary tests](./backend.tests/DecisionEmailBoundaryTests.cs) and [outage retest](#b15) passed. |
| <a name="qa55"></a>QA55 · **Pass** | Inspect both MIME alternatives, recipient and network bindings. Restart and recreate Mailpit without deleting its volume. | [22 Dec · Records](#q20-persist): SMTP test and Mailpit: both alternatives were present. All eight message identifiers and content digests survived the three recovery operations.<br><br>**Earlier (Pass):** [Real SMTP test](./backend.tests/MailpitIntegrationTests.cs) and [Compose checks](#decision-email-verification) confirmed capture and retention. |

#### Session procedure

**[QA34](#qa34) procedure.** Sign in from the trusted frontend using direct credentialed requests; inspect API Set-Cookie flags, reload, sign out and retry protected routes. Test controlled expired/invalid JWT cookies, direct API login with a cookie jar and no-store on authenticated responses.

**Acceptance criteria.** Only the API issues and deletes the cookie. It must be host-only and HttpOnly, with SameSite=Lax, Path=/api and a lifetime of at most one hour. Secure is required over HTTPS, with only the local HTTP exception. Reload keeps a valid session. Sign-out or expiry requires a new login. No JWT appears in browser JavaScript, storage, JSON bodies, URLs or logs.

#### Origin and header procedure

**[QA35](#qa35) procedure.** Send a trusted OPTIONS preflight, then sign in, modify data and sign out with the required header. Repeat unsafe requests, including sign-in and sign-out, with an untrusted, missing, null or mismatched Origin and separately with a missing or incorrect header. Use direct API calls to check enforcement independently of browser CORS. Compare stored data before and after, including GET and HEAD.

**Acceptance criteria.** Only the exact configured origin is allowed with credentials, never a wildcard. Preflight needs no authentication. Invalid unsafe requests return 403 without changing state. Trusted requests with valid credentials and the required header succeed. GET and HEAD do not change business data.

#### Backend review procedure

**[QA42](#qa42) procedure.** Trace a request from controller through service to EF Core; inspect authorisation, validation, transactions and DTO mapping.

**Acceptance criteria.** HTTP concerns remain in the three role-separated controllers; the shared request service coordinates transactions, the calculator is pure, the optional balance helper uses the same scoped DbContext and transaction, and services use EF Core directly. Next.js must not forward API calls, act as a backend for the frontend (BFF) or reverse proxy, authenticate users or enforce core business rules. The browser calls ASP.NET Core directly.

### Candidate-performed manual QA

**22 December 2026 update.** I confirmed that I personally completed the eleven-point Mailpit review and approved the final visual refinement. This is my confirmation, not a reconstruction of individual steps or a claim that I ran the agent’s [delivery probes](#q20-mail).

**18 December 2026.** I performed the two checks below myself. The agent’s regression results and the earlier verification records are reported separately.

<a name="candidate-manual-qa--data-persistence"></a>

#### Candidate manual QA - data persistence

**Pass** ([QA9](#qa9), [NFR-03](#nfr-03)). I checked that the running PostgreSQL container used the persistent named volume `leave_postgres-data`. I ran `docker compose restart`, then `docker compose down` followed by `docker compose up -d`. Existing leave requests, statuses, durations, rejection reasons and decision timestamps remained unchanged. Both employee and manager accounts still worked, and the manager’s pending queue was still correct. I saw no data loss.

<a name="candidate-manual-qa--multi-tab-authentication"></a>

#### Candidate manual QA - multi-tab authentication

**Pass** ([QA48](#qa48), [FR-01](#fr-01), browser UI coverage related to [NFR-04](#nfr-04)). I signed in as an employee in one tab, then signed out and signed in as a manager in another tab in the same browser profile. On returning to the original tab, I saw the login page. The employee dashboard was no longer visible. I did not test API authorisation directly during this check.

To test independent employee and manager sessions simultaneously, sign in as the employee in a normal browser window and as the manager in an Incognito window. This is a separate test setup, not part of the same-profile observation above.

The [authentication regression](#issue-12-frontend-authentication-verification) explains why a previously displayed view can lag a session change until the next check. The candidate observed the original tab on return, not continuously during the switch.

### Mandatory MVP regression

**2026-12-18 · [74b97ea](https://github.com/aspyring/leave/commit/74b97ea) · Windows, Docker Desktop, Chromium.** The agent verified the remote main tip against origin/main and used that exact revision in a separate clone. The following results belong to that run unless explicitly labelled historical. The issue sections below retain the earlier runs; issue closure and screenshots alone are not test results. No candidate-performed QA or hours are inferred.

#### Must-have coverage

The agent tested the implementation at the revision above. GitHub issue links identify the work, not necessarily a closed issue. Earlier observations are grouped by issue below; see [infrastructure verification](#infrastructure-verification) for [#6](https://github.com/aspyring/leave/issues/6). The last column distinguishes the checks performed from outstanding work. The candidate’s later [QA48](#qa48) observation is separate.

| Must | Implementation and issues | Rules / decisions | Regression and remaining risk |
|---|---|---|---|
| [FR-01](#fr-01) | AuthController, AuthService, JWT cookie, AuthProvider and role homes [#8](https://github.com/aspyring/leave/issues/8), [#12](https://github.com/aspyring/leave/issues/12) | [R8](#r8), [D11](#d11), [D15](#d15), [D16](#d16), [D17](#d17), [D46](#d46), [D47](#d47), [D48](#d48) | Verified [QA6](#qa6), [QA10](#qa10), [QA34](#qa34), [QA46](#qa46) locally; [K3](#k3): the production configuration was not tested on a live site. |
| [FR-02](#fr-02) | Leave form → EmployeeLeaveController → LeaveRequestService [#9](https://github.com/aspyring/leave/issues/9), [#13](https://github.com/aspyring/leave/issues/13), [#18](https://github.com/aspyring/leave/issues/18) | [R3](#r3) type only, [R8](#r8), [R18](#r18), [R19](#r19), [R20](#r20), [D38](#d38), [D42](#d42), [D43](#d43) | Verified [QA1](#qa1), [QA7](#qa7), [QA11](#qa11), [QA18](#qa18); [K4](#k4) applies to all future writers. |
| [FR-03](#fr-03) | OwnRequests filter, employee list and detail [#9](https://github.com/aspyring/leave/issues/9), [#13](https://github.com/aspyring/leave/issues/13), [#16](https://github.com/aspyring/leave/issues/16) | [R15](#r15), [D37](#d37), [D39](#d39), [D42](#d42) | Verified [QA2](#qa2), [QA3](#qa3), [QA5](#qa5); [K3.10](#k3-10): recheck ownership whenever a read path is added. |
| [FR-04](#fr-04) | ManagerLeaveController, shared queue and decision dialog [#10](https://github.com/aspyring/leave/issues/10), [#14](https://github.com/aspyring/leave/issues/14) | [R1](#r1), [R8](#r8), [R12](#r12), [R18](#r18), [R19](#r19), [D3](#d3), [D21](#d21), [D22](#d22) | Verified [QA2](#qa2), [QA3](#qa3), [QA4](#qa4), [QA8](#qa8), [QA12](#qa12), [QA29](#qa29), [QA47](#qa47); [K5](#k5): only the pending queue was available. |
| [FR-05](#fr-05) | Decision validation, request columns and shared details [#10](https://github.com/aspyring/leave/issues/10), [#14](https://github.com/aspyring/leave/issues/14), [#16](https://github.com/aspyring/leave/issues/16) | [R2](#r2), [R14](#r14), [R20](#r20), [D23](#d23), [D39](#d39) | Verified [QA3](#qa3), [QA13](#qa13), [QA14](#qa14); [K5](#k5): the confirmation is not a permanent history. |
| [FR-06](#fr-06) | Owner cancel endpoint and confirmation [#15](https://github.com/aspyring/leave/issues/15) | [R13](#r13), [R15](#r15), [R18](#r18), [R19](#r19), [D21](#d21), [D22](#d22) | Verified [QA15](#qa15), [QA17](#qa17), [QA47](#qa47); [K4](#k4) and [K5](#k5): balances cannot yet be restored. |
| [FR-07](#fr-07) | LeaveCalculator, service validation, working-days preview [#9](https://github.com/aspyring/leave/issues/9), [#13](https://github.com/aspyring/leave/issues/13), [#18](https://github.com/aspyring/leave/issues/18) | [R5](#r5), [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20), [D19](#d19), [D20](#d20), [D23](#d23), [D41](#d41), [D43](#d43) | Verified [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40); [K6.1](#k6-1): see the subsequent [holiday checks](#public-holiday-verification). |
| [FR-09](#fr-09) | [#43](https://github.com/aspyring/leave/issues/43): [seed](./backend/Data/PublicHolidaySeed.cs), [request service](./backend/Leave/LeaveRequestService.cs), [calculator](./backend/Leave/LeaveCalculator.cs) and [form](./frontend/src/components/leave-form.tsx) | [R6](#r6), [R9](#r9), [D18](#d18), [D53](#d53)–[D56](#d56) | [QA21](#qa21), [QA22](#qa22), [QA36](#qa36); [calendar evidence and remaining risk](#public-holiday-verification). |
| [FR-12](#fr-12) | [#39](https://github.com/aspyring/leave/issues/39): [periods](./backend.tests/HalfDayTests.cs), [picker](./frontend/src/components/leave-date-picker.tsx) and [shared details](./frontend/src/components/request-details.tsx) | [R5](#r5), [R7](#r7), [R10](#r10), [D7](#d7), [D8](#d8), [D41](#d41) | [QA25](#qa25), [QA20](#qa20), [QA40](#qa40); [results](#half-day-verification). |
| [FR-13](#fr-13) | [#26](https://github.com/aspyring/leave/issues/26): [trigger](./backend/Controllers/ManagerLeaveController.cs), [notification service](./backend/Notifications/LeaveDecisionNotificationService.cs) and [sender](./backend/Notifications/SmtpEmailSender.cs) | [R21](#r21), [R22](#r22), [D57](#d57)–[D59](#d59), [K3.12](#k3-12), [K12](#k12) | [QA50](#qa50)–[QA55](#qa55); [results](#decision-email-verification). |
| [FR-10](#fr-10) | [#47](https://github.com/aspyring/leave/issues/47): [query](./backend/Leave/LeaveRequestService.cs), [dashboard](./frontend/src/components/manager-dashboard.tsx) and [tests](./backend.tests/ManagerHistoryTests.cs) | [R12](#r12), [UC-11](#uc-11), [D60](#d60), [K5](#k5) | [QA12](#qa12); [history verification](#manager-history-verification). |
| [FR-11](#fr-11) | Removed from delivery on 22 December. The original definition remains above. | [D63](#d63), [R11](#r11), [UC-07](#uc-07) | [QA23](#qa23) and the edit cases in [QA24](#qa24) were not run. |
| [NFR-01](#nfr-01) | Browser API client, three workflow controllers, services, EF [#6](https://github.com/aspyring/leave/issues/6), [#7](https://github.com/aspyring/leave/issues/7), [#8](https://github.com/aspyring/leave/issues/8), [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10), [#12](https://github.com/aspyring/leave/issues/12), [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14) | [R18](#r18), [D1](#d1), [D26](#d26), [D42](#d42), [D43](#d43), [D44](#d44), [D45](#d45), [D46](#d46) | Verified [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA9](#qa9), [QA42](#qa42); [K10](#k10): optional services were absent. |
| [NFR-02](#nfr-02) | Dockerfiles, Compose, migration, DatabaseSeed, locks [#6](https://github.com/aspyring/leave/issues/6), [#7](https://github.com/aspyring/leave/issues/7), [#8](https://github.com/aspyring/leave/issues/8) | [D24](#d24), [D25](#d25), [D49](#d49) | Verified [QA26](#qa26), [QA27](#qa27), [QA41](#qa41); [K2](#k2): repeat on the final revision. |
| [NFR-03](#nfr-03) | Named PostgreSQL volume [#6](https://github.com/aspyring/leave/issues/6), [#7](https://github.com/aspyring/leave/issues/7), [#10](https://github.com/aspyring/leave/issues/10), [#15](https://github.com/aspyring/leave/issues/15), [#16](https://github.com/aspyring/leave/issues/16) | [R14](#r14), [D39](#d39) | Verified [QA9](#qa9); [K2](#k2): volume deletion and backups were not tested. |
| [NFR-04](#nfr-04) | Authentication middleware, policies, CSRF and ownership checks [#8](https://github.com/aspyring/leave/issues/8), [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10), [#12](https://github.com/aspyring/leave/issues/12), [#15](https://github.com/aspyring/leave/issues/15) | [R1](#r1), [R8](#r8), [R15](#r15), [D11](#d11), [D15](#d15), [D16](#d16), [D17](#d17), [D46](#d46), [D47](#d47), [D48](#d48), [D49](#d49) | Verified locally [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA10](#qa10), [QA11](#qa11), [QA15](#qa15), [QA28](#qa28), [QA34](#qa34), [QA35](#qa35); See the remaining [K3](#k3) risks below. |
| [NFR-05](#nfr-05) | Transaction, employee FOR UPDATE and version check [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10), [#15](https://github.com/aspyring/leave/issues/15) | [R18](#r18), [R19](#r19), [D21](#d21), [D22](#d22) | Verified [QA8](#qa8), [QA29](#qa29), [QA39](#qa39) and rollback; [K4](#k4) and [K5](#k5): the deferred parts of [QA20](#qa20), [QA24](#qa24) remain open. |
| [NFR-06](#nfr-06) | Shared homes, forms, feedback and dialogs [#12](https://github.com/aspyring/leave/issues/12), [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14), [#15](https://github.com/aspyring/leave/issues/15), [#16](https://github.com/aspyring/leave/issues/16), [#18](https://github.com/aspyring/leave/issues/18), [#19](https://github.com/aspyring/leave/issues/19) | [D12](#d12), [D13](#d13), [D14](#d14), [D28](#d28), [D30](#d30), [D31](#d31) | [QA30](#qa30), [QA46](#qa46), [QA47](#qa47) exercised; [QA44](#qa44) passed the [selected checks](#frontend-accessibility-verification). Broader final QA remains open ([K9](#k9)). |
| [NFR-07](#nfr-07) | DateOnly, UTC, Mauritius formatter and saved DTOs [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10), [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14), [#15](https://github.com/aspyring/leave/issues/15), [#16](https://github.com/aspyring/leave/issues/16), [#18](https://github.com/aspyring/leave/issues/18) | [R6](#r6), [R14](#r14), [R20](#r20), [D23](#d23), [D39](#d39), [D43](#d43) | [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA7](#qa7), [QA18](#qa18), [QA40](#qa40) verified in layers; the device clock may differ from the server clock ([K6.1](#k6-1)). |
| [NFR-08](#nfr-08) | Board, issues, commits and PRs [#3](https://github.com/aspyring/leave/issues/3), [#4](https://github.com/aspyring/leave/issues/4), [#5](https://github.com/aspyring/leave/issues/5), [#11](https://github.com/aspyring/leave/issues/11), [#25](https://github.com/aspyring/leave/issues/25) | [D32](#d32), [D35](#d35) | [QA31](#qa31) was partial. The self-review record and final snapshot remain outstanding ([K10](#k10)). |
| [NFR-09](#nfr-09) | This report and evidence [#20](https://github.com/aspyring/leave/issues/20), [#21](https://github.com/aspyring/leave/issues/21), [#22](https://github.com/aspyring/leave/issues/22), [#23](https://github.com/aspyring/leave/issues/23), [#24](https://github.com/aspyring/leave/issues/24), [#25](https://github.com/aspyring/leave/issues/25) | [D34](#d34), [D35](#d35), [D36](#d36) | [QA26](#qa26) passed. [QA32](#qa32) was incomplete: candidate QA, final documentation and actual hours were outstanding ([K9](#k9), [K10](#k10), [K11](#k11)). |
| [NFR-12](#nfr-12) | ApiExceptionHandler, ProblemDetails, ILogger and persistent errors [#8](https://github.com/aspyring/leave/issues/8), [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10), [#12](https://github.com/aspyring/leave/issues/12), [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14), [#15](https://github.com/aspyring/leave/issues/15), [#19](https://github.com/aspyring/leave/issues/19) | [D29](#d29), [D31](#d31) | [QA45](#qa45) verified locally; [K3](#k3) and [K10](#k10): sample the logs again after changes. |

#### New execution evidence

##### Automated regression tests

- **Backend.** After the locked dependency restores in [section 2](#tests), `dotnet build backend/Leave.Api.csproj --no-restore -c Release` completed with 0 warnings and 0 errors. EF tool 10.0.15 found no pending model changes. The documented Release test command recorded **159 passed, 0 failed, 0 skipped** in 39 seconds. These included isolated calculations and tests against disposable PostgreSQL instances. They covered invalid and expired credentials, policy and ownership checks, calendar overlaps, competing writes, stale versions, timeouts and injected failed or suppressed writes, including rollback and lock release.
- **Frontend.** After a clean npm installation, **17 passed, 0 failed, 0 skipped**. Lint produced no warnings, and strict type checking and the Next.js production build passed. The ESLint 9 deprecation and Node module-type warnings did not block the run.
- **Separate [QA37](#qa37) check.** In the disposable clone the agent set the test clock to 18 December 2026 UTC and changed the cross-year case to 31 December 2026–4 January 2027. All 13 cases passed (13/13). This was a rerun, not additional suite coverage. The agent restored the fixture; no permanent test or application change was needed.

##### Browser automation
The agent used Playwright against the running services. Protected routes redirected guests to login, incorrect credentials produced a generic error, and reloading preserved the signed-in identity. Visiting the other role’s URL returned the user to their own dashboard. Employee 2 initially saw an empty list while Employee 1 had a request. The agent signed out between roles in both journeys.

| Request | Browser result after the owner signed back in | API and database comparison |
|---|---|---|
| Annual `#1`, Friday 5 to Monday 8 March 2027 | The preview and Pending request both showed **2** days. The manager approved it. The owner saw Approved, manager 3 and 19:32 Mauritius time. | The request stored 2.0 days, 15:32:53 UTC and no rejection reason (null). |
| Sick `#2`, 9 March | The form blocked a whitespace-only reason and linked the error to the field. The manager rejected the request. The owner saw Rejected, the trimmed  rejected reason “Synthetic cover unavailable”, manager 3 and 19:33. | The request stored 1.0 day and 15:33:41 UTC. |

Both records reached version 2. Each update timestamp equalled the corresponding decision timestamp.

**Cancellation and conflicts.** The agent dismissed each final confirmation before confirming it. Employee 1 cancelled `#3` (10 March) and saw Cancelled. The manager queue was empty. Resubmitting the same date created Pending request `#4`. While the manager had the approval dialog open, the owner cancelled it through the API. The stale confirmation prompted a fresh review and returned the manager to an empty queue. Both rows were Cancelled at version 2 without decision metadata.

A 1.8-second delay disabled submission. Repeated Enter presses produced one POST and one Pending request (`#7`, version 1). After restart the manager saw both employees’ requests (`#7` and `#8`). Approving Employee 2’s `#8` by keyboard left only `#7`.

**Feedback and access.** The UI explained missing, reversed, past, weekend-only and overlapping dates. The agent observed loading, empty, saved and failed states. Refresh recovered after an interrupted queue GET.

The browser expiry check shortened only the test login cookie lifetime to five seconds. Refresh received a real 401, cleared the protected view and prompted sign-in. Separate API tests covered the unchanged 60-minute JWT boundary. The agent saw no JWT in sampled URLs, JSON or cookies readable by JavaScript. Both web storage areas were empty. Authenticated responses specified `no-store`. The production-mode test host checked Secure cookie issuance and deletion over HTTPS and refusal of HTTP, not a live deployment.

**Accessibility samples:** The sampled views did not overflow at widths of 768 and 1440 px. Tab/Enter reached login, submission, queue, approval and sign-out. Controls had labels and visible 2 px focus outlines. Statuses used text. Escape returned focus to each trigger. axe-core 4.14.1 reported no violations on login, employee list/invalid form, manager queue/review and three dialogs. Incomplete checks: dialog hidden-focus heuristic and login header contrast (computed foreground/base background 12.39:1). The checks did not cover every control, state or assistive technology.

##### Direct API and database checks

The agent used independent demo sessions for direct HTTP requests and inspected the database with `psql`.

- Anonymous reads returned 401. Writes by the wrong role returned 403. Reading or cancelling another employee’s request returned 404. Retrying a final action returned 409.
- Missing fields, malformed ranges, past dates, weekend-only ranges, cross-year submissions, server-controlled fields and blank reasons returned 400.
- Trusted preflight returned 204 with the exact origin and credentials allowed. A missing, null, wrong-port or unrelated Origin, or a missing or incorrect header, prevented login, creation and logout (403). An authenticated GET still worked. HEAD returned 405. The owner’s list did not change. Integration tests covered CSRF rejection for decisions and cancellation and checked that database rows were unchanged.

| Competing POST requests | HTTP outcomes | Stored result |
|---|---|---|
| Employee 2 requested Annual and Sick leave for 5 April 2027. | Annual returned 409; Sick returned 201. | Only Sick `#5` was stored. |
| Approval competed with rejection of `#5`. | Approval returned 200; rejection returned 409. | Approved, version 2, manager 3, no reason. |
| Approval competed with cancellation of `#6`. | Approval returned 409; cancellation returned 200. | Cancelled, version 2, no decision fields. |

SQL confirmed one day for each record. The direct calls alone do not prove the order in which operations acquired the lock. Separate coordinated PostgreSQL tests covered both orders and independent reviewers.

##### Diagnostics and time boundaries

**Time boundary:** The agent set the backend test clock and browser clock separately to 5 April 2027 20:30 UTC. Each rejected 5 April and accepted 6 April. The Compose server kept real time. Request `#9` retained 6 April and was Approved at version 2. The API and database time of 15:41:49 UTC appeared as 19:41 in Mauritius. The browser and server clocks were not synchronised for this check.

**Diagnostics:** The agent matched trace identifiers for ProblemDetails responses with status codes 400/401/403/404/409/500. With only the isolated database stopped, a one-off backend aborted migration/seed startup, manager read showed refresh guidance and a direct 500 trace matched the container error. Refresh recovered after database start. The agent inspected startup, rejected login, submissions, decisions and conflict logs; no demo password, JWT or dummy reason observed. Failure probes were intentional, not product defects.

#### Risk review and release gate

[K1](#k1), [K8](#k8): the core runs with pinned dependencies; time and maintenance cost remain.

[K2](#k2): the agent verified a clean start and retained data on the test machine only.

[K3.1](#k3-1), [K3.2](#k3-2), [K3.3](#k3-3), [K3.4](#k3-4), [K3.5](#k3-5), [K3.6](#k3-6), [K3.7](#k3-7), [K3.8](#k3-8), [K3.9](#k3-9): local HTTP, self-issued tokens, cross-port cookies, demo credentials, bounded stale claims and no copied-token revocation remain [local limitations](#known-limitations); policy, expiry and CSRF tests mitigate but do not eliminate these risks.

[K3.10](#k3-10), [K3.11](#k3-11): the tests confirmed that reads were restricted to the owner and that the API rejected client-supplied server fields.

[K4](#k4), [K4.1](#k4-1) and [K5](#k5): the tests verified that competing writes ran in sequence, failed changes rolled back and the UI recovered from conflicts. Timeouts, direct SQL and new write paths remain risks.

[K6.1](#k6-1): weekday checks passed. [K6](#k6) and [K7](#k7): the holiday and allocation assumptions remain unverified and deferred.

[K9](#k9), [K10](#k10), [K11](#k11): automated samples and linked evidence reduce gaps but cannot replace candidate review.

**Candidate checklist at the time of the regression.** This was not submission sign-off. The [subsequent candidate checks](#candidate-performed-manual-qa) cover persistence and a browser role change. They do not document a direct comparison of API responses with SQL results.

- Repeat both role journeys and cancellation with new dates. Check another owner, session expiry and a stale review.
- Check every keyboard control, contrast and focus at desktop and tablet widths.
- Compare saved API and SQL values before and after restart. Record observations and actual time.
- Confirm pull request self-review, reconcile diagrams and final board evidence, then repeat the clean run on the final revision. Complete mandatory review before starting optional features.

**Reading the earlier evidence.** The following sections describe individual implementation stages. Their exclusions and outstanding actions refer to the revision tested. They are not additional candidate sign-offs, and their test counts are not cumulative.

### Issue [#7](https://github.com/aspyring/leave/issues/7) database verification

Verified locally on PostgreSQL 18.7 using an isolated Compose project and alternate loopback ports. These checks cover the database part of [NFR-01](#nfr-01)–[NFR-03](#nfr-03), [D23](#d23), and [D37](#d37)–[D39](#d39). They do not verify leave workflows or sign-in.

| Check | Result |
|---|---|
| Locked backend restore/build and EF model drift | The build passed without warnings; `migrations has-pending-model-changes` found no difference between the model and the migration snapshot. |
| Schema integrity | The agent ran the migration script twice with `psql` to check that repeating it did not reapply the changes. A rolled-back SQL fixture verified the version default, valid half-day and rejected records, and rejection of invalid dates/duration, inconsistent decision fields, invalid versions, duplicate emails, unknown types and referenced-manager deletion. |
| Startup ([QA26](#qa26), persistence subset) | Both Compose images built and both fresh-volume runs seeded successfully, including the [clean checkout](#clean-checkout-verification). |
| Non-destructive rerun ([QA9](#qa9), [QA27](#qa27)) | Inserted one rejected fixture via SQL, changed an existing account name and type label, and ran `docker compose down` then `docker compose up -d --wait --wait-timeout 120` without deleting volumes. Compared all user, type, request and migration history rows before and after; they were unchanged, including decision metadata and password hashes. |

---

### Issue [#8](https://github.com/aspyring/leave/issues/8) authentication verification

Verified 2026-12-18 (Mauritius) at implementation commit [`8a63f5c`](https://github.com/aspyring/leave/commit/8a63f5c). The planned UI and leave workflow verification is separate.

| Check | Result |
|---|---|
| Locked restore, Release suite and model drift ([QA33](#qa33), [QA41](#qa41)) | **42 passed, 0 failed, 0 skipped** using xUnit, WebApplicationFactory and PostgreSQL 18.7 Testcontainers. No EF model drift. |
| Auth and policy tests ([QA6](#qa6), [QA10](#qa10), [QA28](#qa28)) | All seeded roles, generic failures, legacy rehash, anonymous 401 and wrong-role 403 passed. Role tests use test-host-only routes; these do not pass [QA4](#qa4) or [QA11](#qa11) on real leave operations. |
| Security integration ([QA34](#qa34), [QA35](#qa35), [QA45](#qa45)) | Validated cookie-only transport, exact expiry, bad JWT rejection, secure production-mode cookie and HTTP refusal, disabled production demo seed, CSRF rejection without state changes, safe ProblemDetails and correlated log output without fixture secrets. HTTPS was simulated by the test host, not a deployed TLS connection. |
| Local Compose and direct API ([QA26](#qa26), [QA27](#qa27), [QA34](#qa34)) | Built API and frontend, started fresh PostgreSQL using alternate loopback ports with no database host binding, exercised login/me/logout for all three accounts and both preflight origins, inspected cookie flags and Docker logs, and confirmed account IDs and hashes persisted across a database/API stop and restart. Container SDK 10.0.405 and ASP.NET Core 10.0.16; patched the JWT dependency's [cryptography advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). |
| Clean clone ([QA26](#qa26)) | Copied the example configuration, generated fresh secrets, built and started the three services on separate alternate loopback ports with a new volume, and passed database health, manager login and logout. The existing default-port stack was left untouched. |
| Browser transport ([QA34](#qa34), [QA35](#qa35)) | Existing health button worked. From the running frontend origin, direct browser fetch logged in an employee, exposed safe fields but not Set-Cookie, retained identity after reload, rejected logout without the header without losing the session, then logged out with the header and returned 401. This was a browser transport check, not the future login or protected-route UI. |

After [#8](https://github.com/aspyring/leave/issues/8), the [employee](#issue-9-employee-request-verification) and [manager](#issue-10-manager-endpoint-verification) APIs were verified. Browser sessions are covered by [#12 evidence](#issue-12-frontend-authentication-verification) and employee views by [#13 evidence](#issue-13-employee-frontend-verification); see [#14 evidence](#issue-14-manager-frontend-verification) for the complete browser journeys. Deployed HTTPS remains untested.

### Issue [#9](https://github.com/aspyring/leave/issues/9) employee request verification

Verified **2026-12-18 (Mauritius)** on implementation commit [`68ec996`](https://github.com/aspyring/leave/commit/68ec996). See [#9](https://github.com/aspyring/leave/issues/9), [API contract and manual steps](#employee-requests-api), and implementation commits [`f30b20d`](https://github.com/aspyring/leave/commit/f30b20d) (calculation), [`c6f1c2b`](https://github.com/aspyring/leave/commit/c6f1c2b) (reads), [`bad5330`](https://github.com/aspyring/leave/commit/bad5330) (submission), [`e38526b`](https://github.com/aspyring/leave/commit/e38526b) (locking tests) and [`68ec996`](https://github.com/aspyring/leave/commit/68ec996) (security tests).

| Verification | Observed result |
|---|---|
| Locked restore, Release build and full suite ([QA33](#qa33), [QA41](#qa41)) | Fresh pre-change baseline: **42 passed**. Final `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release`: **107 passed, 0 failed, 0 skipped**, using PostgreSQL 18.7 Testcontainers for API tests. Release build had zero warnings/errors. EF model-drift command reported no model changes. |
| Concurrent requests and rollback ([QA39](#qa39), [K4.1](#k4-1)) | Five focused runs of five tests passed. PostgreSQL wait chains showed queued writers; overlapping submissions across leave types had one success. Compatible requests succeeded; separate employees were not blocked by one another's row locks. Forced lock timeout and injected write failure returned 500, left no partial row and allowed a subsequent submission. |
| Manual isolated Compose API and database ([QA1](#qa1), [QA5](#qa5), [QA9](#qa9), [QA11](#qa11), [QA18](#qa18), [QA35](#qa35), [QA45](#qa45)) | Built the stack on loopback ports 13900/13901, using a separate PostgreSQL volume and no database host port. Health, login, annual/sick submission, own list/detail, role/ownership denial, validation, overlap, CORS, CSRF, logout, and trace-correlated logs matched expectations. Database snapshots showed only the two successful inserts for the completed run. Rows and owner detail were unchanged through down/up without volume removal and re-login. This verified direct API calls and the existing placeholder's availability, not leave UI or a new clean checkout. |

No runtime defect was observed in the final verification. The 409 overlap is distinct from timeout/other 500 failures. Frontend and manager workflows, cancellation, decision writes, balances, holidays, edits and half days were not exercised. Fixture outcomes verify reads and overlap predicates only.

### Issue [#10](https://github.com/aspyring/leave/issues/10) manager endpoint verification

**2026-12-18 (Mauritius)** - [#10](https://github.com/aspyring/leave/issues/10), [contracts and manual steps](#manager-requests-api). Base [`10144d0`](https://github.com/aspyring/leave/commit/10144d0) (merged [#9](https://github.com/aspyring/leave/issues/9)); queue [`e8bbe1d`](https://github.com/aspyring/leave/commit/e8bbe1d), decisions [`c47eba8`](https://github.com/aspyring/leave/commit/c47eba8), concurrency [`5e1b77b`](https://github.com/aspyring/leave/commit/5e1b77b), safe logging [`a27f60c`](https://github.com/aspyring/leave/commit/a27f60c), security tests [`d821f6e`](https://github.com/aspyring/leave/commit/d821f6e). No migration, seed or package changes.

| Check | Observed result |
|---|---|
| Automated regression ([QA33](#qa33)) | Fresh baseline: 107 passed. At [`d821f6e`](https://github.com/aspyring/leave/commit/d821f6e), locked restores and API/test Release builds on SDK 10.0.404 succeeded with zero warnings/errors. `dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release`: **140 passed, 0 failed, 0 skipped** (PostgreSQL 18.7 Testcontainers for integration). EF model check reported no changes. |
| Concurrency ([QA8](#qa8), [QA17](#qa17), [QA24](#qa24), [QA29](#qa29), [QA39](#qa39)) | Five consecutive runs of all 16 employee and manager concurrency cases passed. Repeat the test command with `--filter "FullyQualifiedName~LeaveConcurrencyTests"`. [Manager tests](./backend.tests/ManagerLeaveConcurrencyTests.cs) observed PostgreSQL wait chains, two distinct manager sessions and independent scopes. Approve/approve, approve/reject and reject/reject each produced one 200 and one 409. A changed Pending version blocked both after waiting and during EF save. Same-employee submissions saw the preceding commit; another employee could proceed. |
| Failure and security ([QA4](#qa4), [QA6](#qa6), [QA13](#qa13), [QA34](#qa34), [QA35](#qa35), [QA45](#qa45)) | Three-second lock timeout, forced update error and suppressed update returned 500, not 409. No partial decision was stored and a new call succeeded after the lock was released. The [security tests](./backend.tests/ManagerLeaveSecurityTests.cs) checked roles, expired/invalid cookies, CSRF, CORS, overposting and safe logging. A dummy provider exception exposed a reason in EF logs during development ([B4](#b4)); the strengthened test passed after the fix. |
| Direct API + PostgreSQL ([QA2](#qa2), [QA3](#qa3), [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA8](#qa8), [QA9](#qa9), [QA12](#qa12), [QA13](#qa13), [QA14](#qa14), [QA35](#qa35), [QA45](#qa45)) | Built the API at [`a27f60c`](https://github.com/aspyring/leave/commit/a27f60c) in isolated Compose project `leave-issue10-qa`, loopback 13910/13911, private database, separate volume. Direct Node HTTP calls and in-container psql checked Employee 1 annual leave (11–13 Jan 2027) and Employee 2 sick leave (14–15 Jan). Both appeared in the queue. Role, CSRF, invalid reason, overpost, absent ID and stale-version checks left both rows unchanged. Approval and rejection each stored version 2 with correct manager, timestamp and reason semantics. Queue emptied, repeats returned 409, and each owner retrieved only their own outcome. Logs included the conflict trace without test credentials, cookies or reasons. |
| Restart ([QA9](#qa9)) | After `docker compose down` then `up -d` using the same overrides and volume, full decision rows matched the earlier snapshot and fresh employee sessions returned identical lists/details. The isolated stack was stopped without deleting its volume. |

These were backend and direct HTTP checks, not a new clean checkout or browser journey. For later UI confirmation, stale-review prompts and local timestamp checks, see [#14 evidence](#issue-14-manager-frontend-verification). See [#16](#issue-16-decision-metadata-verification) for the later outcome check. No cancellation, editing, balance or history endpoint was exercised.

### Issue [#12](https://github.com/aspyring/leave/issues/12) frontend authentication verification

2026-12-18 (Mauritius), base [`fee997b`](https://github.com/aspyring/leave/commit/fee997b); API client [`169845e`](https://github.com/aspyring/leave/commit/169845e), Context [`ba7984e`](https://github.com/aspyring/leave/commit/ba7984e), routes/form [`103465c`](https://github.com/aspyring/leave/commit/103465c), retest [`801997a`](https://github.com/aspyring/leave/commit/801997a). Isolated Compose project `leave-issue12-qa`, production Next.js on localhost:13212, ASP.NET Core on localhost:18212, new private PostgreSQL 18.7 volume, dummy users. Used the alternate-port setup described under [employee requests](#employee-requests-api) and separate Playwright Chromium 149 contexts. No committed browser suite ([D33](#d33)).

**Sign-in and routing.** Both protected routes redirected guests to login. An incorrect password returned a generic 401, left an error visible and did not start a session. Employees 1 and 2 reached their respective employee dashboards and the manager reached the manager dashboard. Each user retained the correct identity after refresh. Visiting login or the other role’s route returned them to their own dashboard. After signing out, none could reopen it anonymously. This check did not exercise dashboard actions.

*Related records:* [FR-01](#fr-01), [UC-01](#uc-01), [UC-02](#uc-02), [F1](#f1), [F7](#f7); [QA6](#qa6), [QA10](#qa10), [QA46](#qa46)

**Cookie lifecycle.** The browser sent credentials directly to the API without forwarding. When the identity check was delayed, only the session-checking message appeared. Login and `/me` both returned 200. Logout returned 204 and removed the cookie; `/me` then returned 401. The localhost cookie was HttpOnly, SameSite=Lax, restricted to `/api` and non-Secure for local HTTP. Responses specified `no-store`.

Reloading with an invalid cookie returned the user to login. Removing the cookie and accelerating the browser’s periodic check produced a session-loss explanation, as did signing out without a cookie. The API suite checked exact JWT expiry rather than waiting an hour in Chromium.

*Related records:* [NFR-01](#nfr-01), [NFR-04](#nfr-04), [QA34](#qa34), [QA42](#qa42)

**Origin and header checks.** The trusted OPTIONS request returned 204 and allowed credentials, the exact origin and the required header. The API did not grant CORS access to a different port. Browser sign-in and sign-out sent `X-CSRF-Protection: 1`. Direct login returned 403 without the header or with a missing, null or mismatched origin. Browser sign-out with a missing or incorrect header returned 403 and left the session valid.

*Related records:* [QA35](#qa35)

**Keyboard and form behaviour.** Empty fields and malformed email addresses prevented submission. The UI displayed inline errors and focused the first invalid field. The agent checked visible focus and used Tab and Enter to reach the inputs, password visibility control, submit button and sign-out. The login page fitted widths of 1440, 768 and 360 px without horizontal overflow. A delayed login showed progress and repeated Enter presses sent one POST. A delayed sign-out disabled its button. Both actions displayed success messages.

*Related records:* [NFR-06](#nfr-06), [QA30](#qa30), [QA44](#qa44), [QA47](#qa47)

**Failure recovery.** The UI distinguished interrupted connections from incorrect credentials. A failed initial session check hid protected content and retrying worked. The UI did not claim success after a real CSRF refusal, an interrupted logout, a simulated 500 or a simulated 204 that did not delete the cookie. Retrying succeeded. Simulating a blocked cookie prevented login confirmation. Local and session storage were empty in the contexts checked. The agent found no demo password or JWT pattern in the monitored console, URLs or frontend and API container logs.

*Related records:* [NFR-12](#nfr-12), [QA45](#qa45)

**Regression.** [Test commands](#tests): locked test restore and Release suite **140 passed, 0 failed, 0 skipped**. Node 24.13.0: lint with zero warnings, strict type check and Next.js 16.5.3 production build passed. Both Compose images built.

*Related records:* [QA33](#qa33), [QA41](#qa41)

[D11](#d11)–[D16](#d16), [D24](#d24), [D25](#d25), [D28](#d28), [D29](#d29), [D30](#d30), [D31](#d31) and [D46](#d46)–[D49](#d49) remain unchanged. Context keeps only safe identity and UI state. A visible signed-in tab rechecks every minute and when it becomes visible; displayed identity can lag expiry or another tab’s logout until revalidation. A 401 on the first page load cannot distinguish a new visitor from someone whose session expired. Kestrel’s HTTP Date and cookie Expires differed by 3,600 or 3,601 seconds in browser samples; the API boundary test checks the shared cookie/JWT expiry against issuance, not HTTP Date. This run did not test a deployed Transport Layer Security (TLS) connection, repeat the clean clone, audit all accessibility criteria or exercise the leave screens.

---

### Issue [#13](https://github.com/aspyring/leave/issues/13) employee frontend verification

2026-12-18, base [`c488240`](https://github.com/aspyring/leave/commit/c488240); client [`ddfc7c3`](https://github.com/aspyring/leave/commit/ddfc7c3), dashboard/detail [`a38c60f`](https://github.com/aspyring/leave/commit/a38c60f), form [`06d61e3`](https://github.com/aspyring/leave/commit/06d61e3), retests [`27d320f`](https://github.com/aspyring/leave/commit/27d320f). Isolated Compose project `leave-issue13-qa`, localhost 13213/18213, separate PostgreSQL volume, dummy accounts. Playwright automation against production Next.js in headless Chrome (America/Los_Angeles). No human manual run, manager UI end-to-end pass, or full WCAG claim.

**Request submission.** Starting with an empty list, the agent submitted Annual leave for 8–11 January 2027 and Sick leave for 12 January. Both were saved as Pending. The refreshed list showed two working days and one working day respectively. The agent checked the exact POST fields and CSRF header. A delayed request disabled submission and repeated Enter presses sent no extra POST.

*Related records:* [FR-02](#fr-02), [UC-03](#uc-03), [F2](#f2), [R3](#r3) (type), [R8](#r8); [QA1](#qa1), [QA35](#qa35), [QA47](#qa47)

**Ownership and saved outcomes.** Employee 2 began empty and saved an overlapping date independently. Manager redirected from employee URL; manager API approved `#1` and rejected `#2`. After logout and fresh login the owner saw only their two records, with matching detail status, reason, manager ID 3 and decision time (10:45 UTC → 14:45 Mauritius). Cancelled text checked separately with an intercepted response, not a cancellation. [List](docs/evidence/employee-requests.png) · [Decision](docs/evidence/employee-decision.png)

*Related records:* [FR-03](#fr-03), [FR-05](#fr-05) display, [UC-04](#uc-04), [F4](#f4), [R14](#r14), [R15](#r15), [D39](#d39); [QA2](#qa2), [QA3](#qa3), [QA5](#qa5), [QA11](#qa11), [QA14](#qa14)

**Date validation.** Missing, reversed, past and cross-year dates prevented submission. For a weekend-only range, the UI displayed the field error from the API (400). Overlaps with Pending and Approved requests produced conflict guidance (409). With the browser clock set to 4 January 2027 at 20:30 UTC, the UI blocked 4 January and sent 5 January to the intercepted POST. The server clock was not frozen for this run. Leave dates did not shift.

*Related records:* [FR-07](#fr-07), [NFR-07](#nfr-07), [R5](#r5), [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20), [D19](#d19), [D20](#d20), [D23](#d23), [D41](#d41), [D43](#d43); [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40)

**Navigation and recovery.** The agent checked the loading state, focus on the first invalid field, Tab and Enter navigation and visible outlines. The sampled widths of 360, 768 and 1280 px showed no horizontal overflow. Refresh recovered after an interrupted GET. An interrupted POST and a simulated 500 left a warning visible and prevented resubmission. When the agent discarded an actual 201 response, the saved request appeared in the list without a second submission. Removing the cookie produced real 401 responses for GET and POST with a sign-in explanation. The API tests covered exact expiry.

*Related records:* [NFR-01](#nfr-01), [NFR-04](#nfr-04), [NFR-06](#nfr-06), [NFR-12](#nfr-12), [D12](#d12), [D13](#d13), [D14](#d14), [D15](#d15), [D16](#d16), [D25](#d25), [D28](#d28), [D29](#d29), [D30](#d30), [D31](#d31), [D46](#d46), [D47](#d47), [D48](#d48), [D49](#d49); [QA30](#qa30), [QA34](#qa34), [QA44](#qa44), [QA45](#qa45), [QA46](#qa46), [QA47](#qa47)

**Diagnostics and regression.** Local and session storage were empty. The agent found no demo password or JWT patterns in the monitored console or container logs. After the icon fix, only the expected HTTP failures from negative tests appeared. [Test commands](#tests): lint (zero warnings), strict type check, production and Compose builds passed. There was no frontend test script at this stage. The browser checks used a temporary script. Release backend suite: 140 passed, none failed or skipped.

*Related records:* [QA33](#qa33), [QA41](#qa41), [QA45](#qa45)

### Issue [#14](https://github.com/aspyring/leave/issues/14) manager frontend verification

**18 Dec 2026, Mauritius.** Base [`61ba231`](https://github.com/aspyring/leave/commit/61ba231); contracts [`e08b0a1`](https://github.com/aspyring/leave/commit/e08b0a1), queue/detail [`4fb5e28`](https://github.com/aspyring/leave/commit/4fb5e28), both dialogs and recovery [`0b2b980`](https://github.com/aspyring/leave/commit/0b2b980), accessibility fix and retest [`0b5a689`](https://github.com/aspyring/leave/commit/0b5a689). Temporary Playwright harness, headless Chrome (America/Los_Angeles), production Next.js, isolated Compose project `leave-issue14-qa`, loopback 13214/18214 and private PostgreSQL volume. dummy users only; a second manager (ID 4) was added only to this test database. **Automated browser and database observations, not candidate manual QA.** [Manual steps](#try-both-browser-workflows).

**Role boundaries.** Both roles landed on their own dashboard even via the other URL. Employee redirect made no manager API read. [Queue](docs/evidence/manager-queue.png) showed both employees and IDs in API order, with type, ISO dates, saved duration and Pending text. Users signed out between roles.

*Related records:* [FR-01](#fr-01), [FR-02](#fr-02), [FR-03](#fr-03), [FR-04](#fr-04), [UC-01](#uc-01), [UC-02](#uc-02), [UC-03](#uc-03), [UC-04](#uc-04), [UC-08](#uc-08), [F1](#f1), [F2](#f2), [F3](#f3), [F4](#f4), [R1](#r1), [R8](#r8), [R12](#r12), [R15](#r15); [QA1](#qa1), [QA4](#qa4), [QA12](#qa12), [QA46](#qa46)

**Approval.** Employee 1 submitted Annual `#4`, 8–10 Mar 2027 (3 working days), saw Pending and signed out. The manager opened the latest details, dismissed the dialog and then [confirmed approval](docs/evidence/manager-approval.png). A notification confirmed success and the refreshed queue no longer contained `#4`. The owner signed back in and saw [Approved](docs/evidence/approved-outcome.png). PostgreSQL recorded manager 3, 11:11:46 UTC, a null reason and version 2.

*Related records:* [FR-04](#fr-04), [FR-05](#fr-05), [UC-09](#uc-09), [R14](#r14), [R20](#r20), [D23](#d23), [D39](#d39); [QA2](#qa2), [QA14](#qa14)

**Rejection.** Employee 2 submitted Sick `#5`, 18–19 Mar (2 working days), saw Pending and signed out. Empty and whitespace-only reasons moved focus to the invalid field without sending a POST. The manager [confirmed rejection](docs/evidence/manager-rejection.png). The success notification, refreshed queue without `#5` and [owner result after fresh login](docs/evidence/rejected-outcome.png) matched PostgreSQL: manager 3, 11:11:58 UTC, version 2, “Team coverage is needed on these dates.” trimmed. Both decision times equalled updated times and displayed as 15:11 Mauritius.

*Related records:* [FR-04](#fr-04), [FR-05](#fr-05), [UC-10](#uc-10), [R2](#r2), [R14](#r14); [QA3](#qa3), [QA13](#qa13), [QA14](#qa14)

**Competing decisions.** While approval was open, an isolated SQL update changed the dates and duration of `#2` and advanced its version from 1 to 2. The browser still submitted version 1. The API returned 409 and left the request Pending. The UI warned the manager, refreshed the dates and did not resubmit. After a fresh review, Manager 4 rejected the request before Manager 3 confirmed. The second 409 preserved the winning decision at version 3. Opening the request from an outdated list returned 404 and offered no actions.

In a separate run, the agent released both browser POSTs for `#7` together. Rejection returned 200 and approval returned 409. Both queues emptied. The database recorded only Manager 4, the reason and one version increment. This did not test editing in the UI or balances.

*Related records:* [K5](#k5), [NFR-05](#nfr-05), [F3](#f3), [F7](#f7), [R18](#r18), [R19](#r19), [D21](#d21), [D22](#d22); [QA8](#qa8), [QA24](#qa24), [QA29](#qa29)

**Interrupted decisions and session loss.** The agent inspected direct requests, the HttpOnly cookie, the CSRF header and the exact decision fields. Refresh recovered interrupted list and detail reads. An intercepted 400 retained the rejection reason; a 403 explained the access denial. When both rejection and queue refresh failed, actions remained blocked until a read succeeded. Reopening the same version restored the draft.

The UI treated a simulated 500 as an uncertain outcome, not a conflict. When the agent discarded a real 200 response for `#6`, the UI neither claimed success nor retried. The queue was empty and the database showed one approval. Removing the cookie caused real 401 responses on GET and decision requests with an explanation asking the user to sign in. The API suite covered exact expiry.

*Related records:* [K3](#k3), [K5](#k5), [NFR-04](#nfr-04), [NFR-06](#nfr-06), [NFR-12](#nfr-12), [D14](#d14), [D29](#d29), [D31](#d31), [D46](#d46), [D47](#d47), [D48](#d48), [D49](#d49); [QA30](#qa30), [QA34](#qa34), [QA35](#qa35), [QA45](#qa45), [QA47](#qa47)

**Keyboard and layout checks.** Loading, empty, keyboard retry for both roles, Tab/Shift+Tab containment, visible focus, named alert dialogs, initial Cancel or reason focus, Escape/Cancel without writes, trigger focus restoration and invalid field association checked. Delayed confirmations disabled actions; repeated Enter sent one POST per decision. No horizontal overflow at sampled 360/768/1280 widths. See [B8](#b8); not full WCAG or cancellation coverage.

*Related records:* [NFR-06](#nfr-06), [D13](#d13), [D28](#d28), [D30](#d30), [D31](#d31); [QA30](#qa30), [QA44](#qa44), [QA47](#qa47)

**Persistence and diagnostics.** After Compose restart without volume deletion, four public user records and six full request rows matched the pre-restart snapshot. Fresh owner sessions still showed `#4` and `#5`. No unexpected application console errors, credential/token or test reason matches in monitored console and checked Compose logs; empty local/session storage at login. Next.js DevTools reported no config, session or compilation issues with rejection open in development.

*Related records:* [QA9](#qa9), [QA33](#qa33), [QA41](#qa41), [QA45](#qa45)

**Regression.** ESLint with zero warnings, strict type check, host and Compose production builds passed. There was no frontend test script at this stage. Locked test restore and Release backend regression: **140 passed, 0 failed, 0 skipped**. Candidate manual checks, final regression and clean-checkout review remain separate.

[Regression commands](#tests)

### Issue [#15](https://github.com/aspyring/leave/issues/15) cancellation verification

2026-12-18 · [#15](https://github.com/aspyring/leave/issues/15) depends on [#9](https://github.com/aspyring/leave/issues/9) and [#13](https://github.com/aspyring/leave/issues/13). Verified against main [`ba89f97`](https://github.com/aspyring/leave/commit/ba89f97) plus this branch. Disposable PostgreSQL test databases and a separate Compose project `leave-issue15-qa` (localhost 13215/18215, private DB volume, dummy users). No development DB reset.

**Cancellation permissions.** [Seven API cases](./backend.tests/EmployeeCancellationTests.cs) covered cancellation by the owner and retrieval in a new session. Missing requests and requests belonging to another employee returned 404. Anonymous calls returned 401, role and CSRF failures returned 403, invalid fields returned 400 and stale or final requests returned 409. In direct HTTP checks as Employee 2, `#1` belonged to another employee and returned 404. For `#6` a stale version returned 409, the matching version returned 200 and a repeat returned 409. Responses specified `no-store`.

*Related records:* [FR-06](#fr-06), [UC-05](#uc-05), [F5](#f5), [NFR-04](#nfr-04), [D42](#d42), [D47](#d47), [D48](#d48), [R13](#r13), [R15](#r15), [QA5](#qa5), [QA15](#qa15), [QA35](#qa35)

**Concurrent updates and failures.** [Ten coordinated and failure cases](./backend.tests/CancellationConcurrencyTests.cs) used independent clients. PostgreSQL process IDs confirmed that the clients waited behind the blocking transaction. Two cancellations, or cancellation competing with approval or rejection, produced one 200 and one 409. The tests covered both orders for the manager action. An overlapping submission checked first returned 409. When cancellation completed first, the replacement returned 201. A timeout, a suppressed write and an injected failure each returned 500, left the row unchanged and allowed a later cancellation.

*Related records:* [NFR-05](#nfr-05), [D21](#d21), [D22](#d22), [D23](#d23), [D33](#d33), [R5](#r5), [R18](#r18), [R19](#r19), [QA17](#qa17), [QA39](#qa39), [QA45](#qa45)

**Confirmation and reuse of dates.** Using Playwright in Chromium, the agent submitted `#7` and saw Pending. The named confirmation dialog focused **Keep request**. Tab cycled within the dialog. Escape and **Keep request** both dismissed it without sending a POST. A delayed confirmation showed progress and disabled the controls. Repeated Enter presses sent only one POST. The agent checked the notification and Cancelled details, reloaded the page and checked that the manager queue was empty. Employee 1 then submitted replacement `#8` for 9 March 2027. The dialog fitted a 360 px screen.

*Related records:* [FR-03](#fr-03), [FR-04](#fr-04), [FR-06](#fr-06), [NFR-06](#nfr-06), [D28](#d28), [D31](#d31), [QA15](#qa15), [QA30](#qa30), [QA47](#qa47)

**Stale actions.** A manager reviewing `#2` saw a conflict when trying to approve it after cancellation. The API also blocked rejection. When the manager acted first on `#3` and `#4`, the employee’s refreshed details showed Approved and Rejected respectively, explained the outcome and removed the cancellation control. A simulated outdated Pending view sent version 2 for `#9` when version 1 was stored. The API returned a real 409 without a retry. After a simulated 500 the refreshed view showed Pending. Removing the cookie before confirmation returned the user to login with an explanation.

*Related records:* [K5](#k5), [QA8](#qa8), [QA15](#qa15), [QA47](#qa47)

**Recovery after interruption.** When both the POST and recovery GET were interrupted, the error remained visible and actions were unavailable until a successful refresh. Dropping a committed response reloaded Cancelled without a false success toast ([B9](#b9)). No unexpected console or page errors; guest/expired 401s, intended 409/500 and aborted requests were visible.

*Related records:* [K4.1](#k4-1), [QA45](#qa45), [QA47](#qa47)

**Persistence.** Direct psql comparison across normal DB, API and frontend container restarts matched the selected fields on all eight rows then present (IDs, owners, start dates, statuses, versions, timestamps and decision fields). Six Cancelled rows had version 2, later UTC update times and null decision fields. A new GET by the owner for `#6` matched the original 200 response.

*Related records:* [D23](#d23), [D39](#d39)

**Regression.** Release suite **140 baseline → 157 passed, 0 failed, 0 skipped**. ESLint (zero warnings), strict type check and host/Compose production builds passed. Browser checks were automated, not candidate manual sign-off or a full accessibility audit. [FR-08](#fr-08), [R7](#r7), [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) and balance restoration are not verified.

[Regression commands](#tests)

---

### Issue [#16](https://github.com/aspyring/leave/issues/16) decision metadata verification

2026-12-18 - [#16](https://github.com/aspyring/leave/issues/16) depends on [#10](https://github.com/aspyring/leave/issues/10) and [#13](https://github.com/aspyring/leave/issues/13). Earlier [#10](https://github.com/aspyring/leave/issues/10) and [#14](https://github.com/aspyring/leave/issues/14) evidence covered storage and employee retrieval. The manager saw only a status notification. At [`df18436`](https://github.com/aspyring/leave/commit/df18436) the manager also sees the validated POST response using the employee detail component. This is a confirmation, not [FR-10](#fr-10) history. A lost response cannot be reconstructed from the pending queue.

**Fresh evidence on isolated dummy data.**

**Decision details for both roles.** Playwright: Employee 1 submitted two Annual requests. Manager approved `#1` and rejected `#2`. Each left the queue; each confirmation and the owner's detail after signing back in showed manager ID 3 and 18 Dec 2026, 17:38 Mauritius. Only `#2` showed the trimmed reason. The employee list showed both statuses.

*Related records:* [QA2](#qa2), [QA3](#qa3), [QA14](#qa14), [FR-04](#fr-04), [FR-05](#fr-05), [R2](#r2), [R14](#r14), [D23](#d23), [D39](#d39)

**Persistence.** Compose project `leave-issue16-qa` (13216/18216): psql snapshots matched across down/up without volume removal (three IDs/roles, both request IDs, owners, statuses, versions and decision fields). Manager 3, version 2, decision = update at 13:38:01.867456 and 13:38:07.058192 UTC respectively; approval reason NULL. Owner GETs returned matching Z timestamps; Employee 2 received 404 for both IDs. [QA40](#qa40) was partial at this stage: no single midnight journey used a fixed clock across both systems. The [later regression](#diagnostics-and-time-boundaries) used separate clocks.

*Related records:* [QA9](#qa9), [QA14](#qa14), [K6.1](#k6-1)

**Regression.** Release suite on main [`765134d`](https://github.com/aspyring/leave/commit/765134d) and after UI change: **157 passed, 0 failed, 0 skipped** each. Existing PostgreSQL tests cover blank reasons, forbidden/server-controlled fields, failed writes, terminal retries, stale versions, competing managers and cancellation races ([QA8](#qa8), [QA13](#qa13), [QA15](#qa15), [QA24](#qa24), [QA29](#qa29)). Pending and Cancelled have no decision fields. No duplicate tests added. Backend log search found no dummy reason. Frontend strict lint, production build, type check and Compose build passed.

*Related records:* [QA33](#qa33), [K3](#k3), [K4](#k4), [K5](#k5)

**Risk review.** [K3](#k3) ([NFR-04](#nfr-04)): the cookie policy, CSRF and ownership checks did not change. The UI shows the manager ID, not account details.

[K4](#k4) and [K5](#k5) ([NFR-05](#nfr-05), [D21](#d21), [D22](#d22), [D39](#d39), [R13](#r13), [R14](#r14), [R19](#r19)): after locking the employee row, the service checks the Pending state and reviewed version again. It saves the status, actor, UTC time, reason and version together. A competing decision cannot replace the first committed outcome.

[K6.1](#k6-1): both roles use the same Mauritius time formatter. [K10](#k10) and [K11](#k11): the saved confirmation is not decision history. Candidate review remained open. This check revealed no new persistence defect and did not change the design.

### Issue [#18](https://github.com/aspyring/leave/issues/18) working-day consistency

2026-12-18 - [#18](https://github.com/aspyring/leave/issues/18) depends on closed [#9](https://github.com/aspyring/leave/issues/9). For [UC-03](#uc-03), [FR-02](#fr-02), [FR-07](#fr-07), [NFR-07](#nfr-07) and [R5](#r5), [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20), the form counts weekdays including both endpoints whenever dates change and validates again on submit. Only type and dates are sent. [D19](#d19), [D20](#d20) reject zero weekdays and cross-year requests. [D23](#d23): the form compares dates with today in Mauritius and advances ISO dates in UTC rather than device time. [D43](#d43): the API calculator remains authoritative. Confirmation and saved views use the returned `daysTaken` rather than recalculating historical records.

**Local results at [c450bff](https://github.com/aspyring/leave/commit/c450bff).**

**Backend tests.** Base [7b01470](https://github.com/aspyring/leave/commit/7b01470): 157 backend tests passed. Final: 159 passed, none failed or skipped (15 calculator tests including new Friday-Sunday and leap cases). Run `dotnet test backend.tests --no-restore -c Release`; append `--filter FullyQualifiedName~LeaveCalculatorTests` for the subset.

**Frontend tests.** From frontend: `node --test working-days.test.mjs` 17/17, including missing/impossible, past, reversed, year boundary, upper sentinel and Mauritius midnight. `npm run lint -- --max-warnings 0`, `npm run typecheck` and `npm run build` succeeded.

**Duration across all views.** The isolated Compose project `leave-issue18-qa` used ports 13218/18218 and a fresh PostgreSQL database. In Playwright, Employee 1 chose Annual leave from Friday 4 to Monday 7 June 2027. Neither weekday was a holiday. The preview showed 2 days. Pressing Enter sent only `leaveTypeCode`, `startDate` and `endDate`. The API returned 201 for `#1` with `daysTaken` of 2. The confirmation, My requests, detail and manager queue all showed 2 days. The database showed Pending with `days_taken` of 2.0. Employee 2 submitted Sick leave directly for 11–14 June. For `#2` the API and queue showed 2 and SQL showed 2.0.

*Related records:* [QA18](#qa18), [K6.1](#k6-1)

**Validation and layout.** For February 2027, the live preview showed 1 day for 1 February, 5 for 1–5 February, 1 for 5–7 February and 1 for 6–8 February. Reversing the dates, crossing years or clearing the end date replaced the estimate. Pressing Enter for 6–7 February displayed weekday guidance and focused End date. A direct POST for 12–13 June returned 400. The only request at that point (`#1`) and its full-row checksum were unchanged. The preview showed 3 days for 28 February to 1 March 2028 in a 320 px frame (client and scroll widths both 305 px).

*Related records:* [K9](#k9)

[K6.1](#k6-1): matching cases mitigate drift; device clock and time zone data can still differ from the server. [K9](#k9) checks are samples, not an accessibility audit. [K10](#k10), [K11](#k11): evidence scoped to these builds; candidate review pending. The initial browser session check failed during API startup. Retry reached login. The checks found no calculation discrepancy or product defect. [K6](#k6) unchanged: no holiday deduction, coverage-year gate or half days; no holiday or half-day QA sign-off. Neither balances nor [D1](#d1)–[D49](#d49) changed.

### Leave balance verification

**19 December 2026 · Agent-executed checks for [#17](https://github.com/aspyring/leave/issues/17).** The candidate approved the scope, including [D50](#d50), [D51](#d51) and [D52](#d52). The following checks used dummy data. They are separate from the [candidate's earlier checks](#candidate-performed-manual-qa). The normal development database was not inspected or upgraded.

**Baseline and final regression.** On [`8550409`](https://github.com/aspyring/leave/commit/85504092d9b43806be054d7dafa290e76ddd9f4e), the [documented checks](#tests) passed with 159 backend and 17 frontend tests. The Release build had no warnings or errors. Locked restores, EF Core model check, ESLint, Next.js production build and strict type checking passed. After implementation the agent recorded **193 backend tests passed** in 74 seconds and **26 frontend tests passed**, with no failures or skips. The model check found no pending changes, lint had no warnings and the frontend build and type check passed. The existing Node module-type and ESLint deprecation notices did not prevent the checks.

**Schema and upgrade ([QA27](#qa27), [QA49](#qa49)).** The [migration](./backend/Data/Migrations/20261219004915_AddLeaveBalances.cs) added the balance table without rewriting requests. [Schema tests](./backend.tests/LeaveBalanceSchemaTests.cs) checked duplicate keys, invalid years, negative and excessive amounts, non-numeric values and half-day precision. The [upgrade tests](./backend.tests/LeaveBalanceUpgradeTests.cs) started with the original migration. For Annual leave, two stored Pending days plus five Approved days left 15, even though the Pending range covered three weekdays. Rejected and Cancelled rows consumed nothing. Restart restored a missing Sick row without altering request history or the existing account hash. Excess usage, unsupported active or terminal history, and incorrect stored allocations or remaining values each stopped startup without automatic repair.

**Reservation and isolation ([QA19](#qa19), [QA38](#qa38)).** [Lifecycle tests](./backend.tests/LeaveBalanceLifecycleTests.cs) used a controlled 2026 clock for leave in both years. They exhausted each 2027 allocation exactly, refused further leave, checked stale and repeated transitions and compared saved balances against an independent sum in a fresh database scope. The 2026 approval, rejection and cancellation cases kept the following year's reservation intact through a restart. A normal host refused 2028 and 9999; only the [finite-date test host](./backend.tests/EmployeeLeaveSubmissionTests.cs) also provisioned 9999. This is not holiday coverage ([QA22](#qa22)) or edit verification ([QA23](#qa23)).

**Competing writes ([QA20](#qa20), [QA29](#qa29), [QA39](#qa39)).** The [concurrency tests](./backend.tests/LeaveBalanceConcurrencyTests.cs) held the employee row and observed blocked PostgreSQL sessions before releasing it. With two Annual days left, two non-overlapping two-day submissions returned 201 and 400, including when the row had to be created. Two restarting hosts also reconciled one missing row. At zero, submission before restoration failed; submission after rejection or cancellation succeeded. Existing decision, cancellation, overlap and timeout tests now check balances too. Failed or suppressed balance writes returned 500, preserved the prior state and released the lock. A later explicit attempt succeeded. These controls address [K4](#k4), [K4.1](#k4-1) and [K5](#k5); direct database writers can still bypass them.

**Access and failure handling ([QA5](#qa5), [QA35](#qa35), [QA45](#qa45)).** The [employee balance tests](./backend.tests/EmployeeBalanceTests.cs) checked the four-field response, no-store caching and different employee totals. An injected employee identifier could not change the owner. Missing or expired sessions returned 401, a manager received 403 and an unsafe submission without the trusted origin was refused. Missing or inconsistent rows produced a correlated error rather than a write on GET. The full regression included existing cookie, origin, header and logging checks. The agent found no dummy rejection or database error markers in the captured failure logs. The remaining session limitations under [K3](#k3) still apply.

**Browser and database comparison ([QA19](#qa19), [QA44](#qa44), [QA47](#qa47)).** Temporary Playwright automation used independent employee and manager contexts on loopback ports 17317 and 17318. The employee selected the year by keyboard. At 1280 and 768 pixels the sampled employee views had no horizontal overflow. The manager reviewed requests at 820 pixels. These are samples, not a full accessibility audit.

| Employee 1, Annual leave in 2027 | Available after refresh |
|---|---:|
| The employee started with the seeded allocation. | 22 days |
| The employee submitted five days and the manager approved them. | 17 days before and after approval |
| The employee submitted three days and the manager rejected them. | 14 days, then 17 days |
| The employee submitted two days and cancelled them. | 15 days, then 17 days |
| The API refused 18 days and focus returned to the leave type. | 17 days |
| The employee submitted exactly 17 days. The API then refused another day. | 0 days |

Sick leave remained at 15 days. PostgreSQL showed eight balances and four requests: Approved (5), Rejected (3), Cancelled (2) and Pending (17). The first three were version 2 and the Pending row was version 1. The employee's 2026 Annual balance and the other employee's Annual balances remained at 22. After recreation, the agent rechecked zero availability, the [singular message fix](#b10), the unsupported-year error, a delayed response during year switching, a failed balance lookup with the request list still visible, successful retry and redirection to sign-in after clearing cookies.

**Persistence and recovery ([QA9](#qa9), [QA49](#qa49)).** In the isolated Compose project `leave-qa17-b941`, the ordered full-row comparison of users, requests and balances gave the same checksum (`06140336a9043ec06b135aba08c14bd1`) after rebuilding the backend, restarting it, restarting the stack, recreating containers with the same volume and restoring a custom-format dump into an empty test database. The [read-only report](./docs/balance-preflight.sql) returned eight consistent rows, then eight missing rows on a separate copy with only the core tables. On a deliberately altered restored copy it flagged a 2028 Rejected request, 23 days used against 22 and an inconsistent remaining value. The agent verified project ownership before removing the temporary containers, network, application images, test volume and configuration. The [existing database procedure](#upgrading-an-existing-database) remains unexecuted on the candidate's installation.

### Public holiday verification

**21 December 2026 · Agent checks for [#43](https://github.com/aspyring/leave/issues/43).** Both dependencies, [#17](https://github.com/aspyring/leave/issues/17) and [#18](https://github.com/aspyring/leave/issues/18), were closed. [#39](https://github.com/aspyring/leave/issues/39) remains separate. These results extend, rather than replace, the earlier weekend and balance evidence.

**Regression.** The [documented commands](#tests) on [upstream main at the start](https://github.com/aspyring/leave/commit/e9df57ae979125a03a249766e68a601427ff2255) passed 193 backend and 26 frontend tests. The final backend run passed 213 tests. The first frontend run after implementation passed 35 tests. After the [validation-order fix](#b12), all 36 frontend tests passed. Neither final run had failures or skips. The Release build with XML generation had no warnings or errors. Both XML files parsed successfully (272 API and 224 test members). EF reported no pending model changes. ESLint with zero warnings, strict type checking, the Next.js production build and the isolated Compose builds passed. Existing exact-balance and concurrency fixtures were extended to retain their original charges, not given weaker assertions.

**Calendar and validation ([QA21](#qa21), [QA22](#qa22), [QA36](#qa36)).** The [schema tests](./backend.tests/PublicHolidaySchemaTests.cs) checked date sets, duplicate keys, missing and blank names, repeat seeding and conflicting data. Ordered SQL rows matched the [notices](#mauritius-public-holidays), including both names on 1 February. The [startup conflict diagnostic](#b11) now identifies the calendar without exposing or changing the row. All three schema checks passed on retest. The [controlled-clock tests](./backend.tests/PublicHolidaySubmissionTests.cs) charged one day for 15–16 September 2026, two for 6–10 November 2026 and one for 5–7 September 2027. They refused 10 March and 29 October–2 November 2027. With the clock set to 1 January 2025, both 4 January 2025 and 1 January 2028 returned the supported-year error before the weekend error. Cross-year validation still came first.

**Integrity ([QA19](#qa19), [QA20](#qa20), [QA27](#qa27), [QA49](#qa49)).** The [upgrade test](./backend.tests/PublicHolidayUpgradeTests.cs) began at the balance migration. All five historical rows across four statuses and the original entitlement matched after upgrade and after rebuilding a missing balance. Cancellation and rejection each returned three saved days, not two recalculated days, leaving 21 Annual days after the Approved charge. [Exact-balance tests](./backend.tests/LeaveBalanceLifecycleTests.cs) exercised both categories. [Coordinated PostgreSQL writers](./backend.tests/LeaveBalanceConcurrencyTests.cs) sharing only Independence Day returned 201 then 409. Trigger failures rolled back writes. The [endpoint tests](./backend.tests/PublicHolidayApiTests.cs) removed one date, removed a year, changed a name, substituted a date without changing the count and made the table unavailable. In each case GET and submission returned 500 with no new request or balance change.

**Browser and HTTP checks.** The isolated project `leave-issue43-qa` used loopback ports 13243/18243, synthetic accounts and a private PostgreSQL volume. Playwright used separate Chromium contexts in the Los Angeles time zone. Christmas stayed on 25 December. For 11–15 March 2027 the preview showed two days and 22 → 20 Annual days. Enter sent only the type and dates. History, detail and the saved charge agreed. Approval kept the charge, rejection returned one day for 5–7 September, and cancellation returned two for 6–8 April. The first script closed pages before confirming writes. SQL showed Pending, so the agent waited for HTTP outcomes and checked persisted states rather than relying on dialog text.

The [provisional annotation](./docs/evidence/holiday-provisional.png) and weekend explanation were visible. A delayed prior-year response did not replace the new preview. A holiday-only submission focused the invalid end date. At 768 pixels there was no horizontal overflow. Blocking the calendar GET [hid both estimates](./docs/evidence/holiday-unavailable.png) but retained the actual balance. Keyboard retry restored both estimates; with the GET blocked again, the API accepted the valid April request. These samples do not complete the wider [QA44](#qa44) accessibility review.

Direct HTTP checks returned 401 anonymously, 403 for a manager and 400 for absent, malformed and unsupported years. Both calendars were ordered and marked `no-store`. Missing CSRF protection and a wrong origin returned 403, a foreign request returned 404, and a supplied duration, insufficient balance, holiday-only or cross-year dates returned 400. Employee 2 reserved one day for 11–12 March 2027 and two for 24–28 December 2026. The shared holiday produced 409 on a competing request.

**Persistence ([QA9](#qa9), [K7.1](#k7-1)).** A synthetic five-day historical reservation for 28 October–3 November 2027 displayed as five in both roles while a new preview showed two. Independent SQL found zero mismatches across eight balances using saved Pending and Approved consumption. Ordered full-row checksums for six requests (`e8e023cd76b9306648703078ea13d55e`), eight balances (`7fb5a5e02cbe440ee039af45f7c6e5c4`) and 31 calendar dates (`42fc9e1f78c2254f731fc5fd86d93c95`) matched after restart, forced container recreation with the same volume and a custom-format dump restored into a separate empty test database. The [preflight report](./docs/balance-preflight.sql) returned eight consistent rows. The candidate’s database was not accessed or upgraded. Future official corrections remain a [calendar risk](#k6).

**Final review.** The agent compared all 31 dates, weekdays and names in this report with the isolated PostgreSQL rows. The checksums above still matched after the final frontend rebuild and browser retest. After checking project labels and the mounted volume, the agent removed the three QA containers, project network, two application images and the dedicated test volume. The [existing installation procedure](#upgrading-an-existing-database) restores the previously missing setup section; no development upgrade was performed.

### Half-day verification

**Calendar dismissal retest, 21 December 2026 ([B14](#b14)).** The agent tested the production frontend in Playwright Chromium with isolated API fixtures and a Los Angeles browser clock. The range 9?11 March 2027 excluded the holiday on 10 March and previewed two days. **Use this day** previewed one day. Changing the half-day date to 16 March left the booked morning disabled; selecting the afternoon previewed 0.5 days and a balance of 21.5. All 41 frontend tests passed before and after the fix. Lint, strict type checking and the production build passed. This retest did not use a database.

On 21 December 2026 the agent verified [#39](https://github.com/aspyring/leave/issues/39) after [#44](https://github.com/aspyring/leave/pull/44) merged holiday support. The [picker](./frontend/src/components/leave-date-picker.tsx) composes the [Base Nova Calendar](https://ui.shadcn.com/docs/components/base/calendar) and [Popover](https://ui.shadcn.com/docs/components/base/date-picker) with `react-day-picker` 10.0.3 and `date-fns` 4.4.0. One month leaves space for the names of holidays and a booking legend. Date-only strings cross the API boundary. The [conversion helpers](./frontend/src/lib/calendar-date.ts) use the Mauritius zone rather than slicing the UTC instant, which can fall on the previous date ([D23](#d23), [K6.1](#k6-1)).

**Regression.** The [test commands](#tests) on [main](https://github.com/aspyring/leave/commit/0e5685f2315b937206f0fb212cc6a2321f4919fc) passed 213 backend and 36 frontend tests. The final runs passed **229 backend and 41 frontend tests**, with no failures or skips. Locked restores, the Release build with `-p:GenerateDocumentationFile=true` (no warnings or errors), XML parsing (274 API and 233 test members), the EF model check, clean `npm ci --no-audit`, lint with zero warnings, strict type checking and production builds passed. No migration was needed.

**Period and balance checks.** The [API tests](./backend.tests/HalfDayTests.cs) exercised all nine pairs against Pending and Approved leave across types, explicit invalid values, weekend and holiday refusals, both years and repeated transitions ([QA17](#qa17), [QA19](#qa19), [QA25](#qa25), [QA38](#qa38)). A half must cover exactly one calendar date, not a longer range containing just one working day. The [contention tests](./backend.tests/LeaveBalanceConcurrencyTests.cs) observed independent writers waiting in PostgreSQL: matching halves conflicted, opposite halves succeeded with enough balance, and only one spent the last 0.5. A competing rejection and cancellation restored once. Failed and suppressed balance writes rolled back ([K4](#k4), [K4.1](#k4-1), [QA20](#qa20), [QA39](#qa39)). [Reconstruction and refund checks](./backend.tests/PublicHolidayUpgradeTests.cs) retained an original 0.5 charge even on a date now excluded ([D54](#d54), [QA49](#qa49)).

**Agent browser checks.** Playwright ran Chromium against production Compose project `leave-39-qa` with synthetic accounts, separate contexts, loopback ports 13339/18339 and private PostgreSQL. The agent exercised the following journeys:

- [10–15 March 2027](./docs/evidence/half-day-range.png) included provisional Eid-Ul-Fitr, a Friday holiday and a weekend. The preview and saved charge were two days. The calendar also showed both names on 1 February 2026. A holiday-only or weekend-only period was invalid. Browsing 2026 retained the selected 2027 balance. A late calendar response did not replace the selected year's estimate ([QA21](#qa21), [QA36](#qa36), [QA37](#qa37)).
- [A booked morning](./docs/evidence/half-day-availability.png) left [the afternoon selectable](./docs/evidence/half-day-preview.png) but blocked a full range containing that date. Both halves on 11 March were submitted. The manager [approved the morning](./docs/evidence/half-day-manager.png) and rejected the afternoon. The owner saw the reason and cancelled a separate Sick half. With 0.5 Annual days remaining the owner could reserve [one more half](./docs/evidence/half-day-detail.png), but not another at zero.
- A stale booking produced 409; refreshing after release restored selection. Failure to load bookings showed unknown availability. A [failed holiday read](./docs/evidence/half-day-retry.png) hid both estimates, retained the current balance and allowed server validation. The API refused a holiday and accepted a working half. Retry kept the invalid date visible but cleared its period ([D55](#d55)). The [damaged-calendar tests](./backend.tests/PublicHolidayApiTests.cs) also refused writes when server verification failed.
- Chromium checks covered Los Angeles, Tokyo, UTC and Mauritius, navigation across months, clearing, mode changes, a single full date, keyboard selection, focus return and widths from 375 to 1280 pixels. See [B13](#b13). Installing the test clock before page load broke JavaScript Date subclass identity and showed the wrong month. Native clocks showed the correct month in all four zones. Advancing the clock after load and resuming the form invalidated yesterday at Mauritius midnight ([QA40](#qa40)). This was a sample, not a full assistive technology audit ([QA44](#qa44)).
- An identity change cleared the previous form. Direct API checks returned 401 anonymously, 403 for the wrong role, missing CSRF header or wrong origin, 404 for foreign detail, 400 for invalid periods or supplied duration and 409 for duplicate Morning or terminal cancellation ([K3](#k3), [QA35](#qa35), [QA48](#qa48)).

**Persistence.** Independent SQL found no mismatches across eight balances. Employee 1 retained 21 Annual and 15 Sick days for 2027; Employee 2 retained 20 and 14.5. Ordered, full-row JSON comparisons of eight requests, eight balances and 31 holidays matched after both restart and forced recreation with the same volume ([QA9](#qa9)). After checking ownership, the agent removed only the isolated project's containers, network, application images and volume. No development database was accessed. Calendar and booking reads are snapshots; the locked API check remains decisive. Candidate review is outstanding.

### Decision email verification

**21 December 2026 · agent checks for [#26](https://github.com/aspyring/leave/issues/26).** The baseline was [53ba5c4](https://github.com/aspyring/leave/commit/53ba5c41592d6ca50b2964b21dd914df01faed00), including the [calendar dismissal fix](#b14). The candidate approved local capture and [sequencing ahead of frontend refinement](#38-changes-to-the-plan). These checks are not candidate-performed QA.

**Trigger and limits.** The [manager controller](./backend/Controllers/ManagerLeaveController.cs) awaits notification only after the decision service returns a committed result and disposes its transaction. The [notification service](./backend/Notifications/LeaveDecisionNotificationService.cs) reads the matching revision, outcome, owner and authenticated reviewer from PostgreSQL. The [renderer](./backend/Notifications/LeaveDecisionEmailTemplate.cs) uses the original charge, not the current holiday calendar ([D54](#d54)). It encodes dynamic HTML and includes the saved reason only on rejection. Neither endpoint accepts email fields.

The request cancellation token still applies before commit. Afterwards, a separate three-second deadline linked to host shutdown covers the lookup and attempt. Within that budget the [sender](./backend/Notifications/SmtpEmailSender.cs) allows one second to resolve and connect and two seconds to send. Cancellation is cooperative, not a hard limit on the whole HTTP request. A late native name lookup cannot start SMTP. Lookup, preparation, transport or disposal failures produce a safe warning, not a failed decision. A lost acknowledgement could mean the server already accepted the message, so the API does not retry. A crash after commit can lose the notification ([K12](#k12)). A production transactional outbox could save a delivery job with the decision and let a worker retry independently; it would still need duplicate handling and would not guarantee inbox delivery.

**Automated regression.** The [documented commands](#tests) passed 229 backend and 41 frontend tests before the change. At local revision `ebf6c35`, 246 backend and 41 frontend tests passed, none failed or skipped. Both locked restores, Release build with `-p:GenerateDocumentationFile=true` (zero warnings or errors), XML parsing (311 API and 260 test members), EF model check, `npm ci --no-audit`, lint, production build and strict type checks passed. `dotnet package list --project <project> --include-transitive --vulnerable --no-restore` reported no known vulnerabilities for either project against NuGet.org. A concurrent rebuild briefly hit a Windows file lock; the sequential rerun passed. No migration or frontend changes were required.

The focused run passed 97 security, contention and notification cases. With delivery paused, a separate PostgreSQL connection saw the rejection, version 2, manager metadata and 22 restored Annual days, and acquired the employee row with `FOR UPDATE NOWAIT` before the HTTP response completed. Ten competing-writer cases passed again alongside real SMTP. After [B15](#b15), all eight boundary and Mailpit cases passed again. The [Mailpit API](https://mailpit.axllent.org/docs/api-v1/) supplied the list, individual HTML and text, and raw MIME for parsing. The transport test used dynamic loopback ports, not the Compose inbox.

**Playwright and Compose.** On Windows, Docker Engine 29.10.1 and Compose 5.8.1, the agent ran project `leave26qa` with fresh synthetic credentials, separate volumes, application ports 3026 and 8126 on `localhost` and Mailpit on `127.0.0.1:8026`. Neither PostgreSQL nor SMTP had a host binding. Separate Chromium contexts submitted through the API and decided in the UI. Checks included initial dialog focus, Escape, blank rejection feedback, Tab and Enter through review and confirmation, success feedback and the empty queue. These are targeted checks, not completion of [#19](https://github.com/aspyring/leave/issues/19) or [QA44](#qa44).

- The [approval](./docs/evidence/decision-email-approved.png) for request `#1` showed two Annual days for 9–11 March 2027, excluding the provisional holiday. Employee 1 still had 20 days. A repeat returned 409 with no extra capture.
- The [rejection](./docs/evidence/decision-email-rejected.png) for `#2` showed Afternoon, 0.5 working day and the saved reason. Both email links opened the protected employee route in fresh contexts. Sign-in displayed each correct outcome, including [Employee 2's restored 15 Sick days](./docs/evidence/decision-email-employee.png). The employee cookie did not accompany requests to the inbox host.
- After a Morning approval, three capture IDs and their bodies survived both `restart mailpit` and `up -d --no-deps --force-recreate mailpit` in the isolated project. Stopping Mailpit did not prevent backend restart or decisions. After the [resolver fix](#b15), browser fetch timings for rejection were 1,146 and 1,018 ms offline, then 82 and 19 ms online. These small samples are not the load test in [QA43](#qa43). The four offline decisions were not replayed.
- Mailpit listed six captures. Independent SQL confirmed ten terminal rows at version 2 with manager and decision time, and verified all eight balances against allocation minus Pending and Approved usage. The final 2027 Annual balances were 19.5 and 21.5; both Sick balances were 15. The agent also built a clean local clone at `ebf6c35` as `leave26clean`, with new secrets and separate storage, and repeated both decision journeys. Only these test projects were removed. No development database or existing inbox was used.

### Manager history verification

21 December 2026. Codex verified [#47](https://github.com/aspyring/leave/issues/47) against [FR-10](#fr-10), [R12](#r12), [UC-11](#uc-11) and [QA12](#qa12). This extends the [original confirmation checks](#issue-16-decision-metadata-verification), not the candidate's manual QA.

**Automated checks.** Locked restore and `dotnet test backend.tests --no-restore -c Release` gave 246 baseline passes and 248 after implementation, with no failures or skips. The 35 manager tests included anonymous, employee and stale-role denial, two managers reading identical results, equal decision times, a legacy one-day charge spanning several weekdays and a competing decision observed by the losing reviewer. The full suite retained balance, concurrency, holiday, half-day and email coverage. EF reported no model change. In the frontend, `node --test *.test.mjs` passed 41 tests before and after. Lint with zero warnings allowed, production build and type checking passed.

**Browser and API.** In isolated Compose project `history47` (UI 13470, API 18470, Mailpit 18425), Playwright saw empty history. Direct employee API submissions created two half days. The manager saw both, approved the afternoon and rejected the morning. The queue went from two to one to empty. History showed the rejection first. Keyboard checks covered view selection, filtering, opening details, confirmation and returning to the focused filter. The empty Rejected filter differed from empty history. Read-only details showed employee, dates, period, charge, outcome, manager, Mauritius time and the reason only for rejection.

**Recovery and persistence.** Injected 503 responses on the queue after approval and history after rejection showed read errors separately from success. Refresh recovered both without another write. Switching away from a held history read cancelled it; a late 401 did not replace the current view. Both outcomes survived reload, sign-out and sign-in, application restart and recreation of all four containers with volumes retained. Independent SQL before and after recreation showed the same manager ID, timestamps, reason and 0.5-day charges. Annual balances were 21.5 and 22 days respectively. Mailpit retained exactly two messages. Only the isolated project was removed.

**Limits.** History is a snapshot, not a live feed. Reopen or refresh it for another manager's changes. A missing confirmation does not prove rollback: check both lists before acting again ([K5](#k5)). The full-list trade-off is recorded in [D60](#d60). Broader keyboard and visual review remains with [#19](https://github.com/aspyring/leave/issues/19).

### Frontend accessibility verification

**22 December 2026, Mauritius.** For [#19](https://github.com/aspyring/leave/issues/19), the agent started from [the merged history revision](https://github.com/aspyring/leave/commit/a4c4ee8). The original completion check is that loading, empty, error and success states exist and every control is usable by keyboard. These are selected checks under [NFR-06](#nfr-06), not certification of WCAG conformance.

The original audit labels map to [A01 — validation](#b17), [A02 — retry focus](#b18), [A03 — filter retention](#b19), [A04 — input boundaries](#b20) and [A05 — destructive contrast](#b21). Live testing also found [calendar labelling](#b22), [authentication focus](#b23) and [session headings](#b24). Each record below includes the reproduction, cause, correction and observed retest.

The compact header keeps the theme available before and after authentication. The [theme selector](./frontend/src/components/theme-picker.tsx) waits for hydration before reporting the saved choice. The [root layout](./frontend/src/app/layout.tsx) allows the theme script to change the root class and colour scheme before React takes over. System follows the operating system; explicit preferences survive navigation, reload and sign-out/in. No session data goes into theme storage. The dependency supports the installed React 19 line ([D61](#d61)).

The [shared list](./frontend/src/components/request-list.tsx) keeps each row a single keyboard stop. The employee status filter does not change the balance year or make another request. The manager queue is oldest first. History is newest first and its details have no decision controls ([D60](#d60), [D62](#d62)). Refresh replaces the snapshot, not the filter. The [availability hooks](./frontend/src/components/use-availability.ts) distinguish missing data from a free period. Saved durations are displayed without recalculating them against today's holidays.

#### Colour and calendar follow-up

**22 December 2026, after candidate review.** The application retained its layout and [theme architecture](#d61). Shared [colour tokens](./frontend/src/app/globals.css) now separate Zinc supporting text from stronger dates and durations. Indigo highlights availability, active navigation, filters and selection. The [same status component](./frontend/src/components/request-details.tsx) pairs each outcome with a distinct surface and a text label, including in read-only history.

Comparison with the earlier calendar showed that [explicit dismissal](https://github.com/aspyring/leave/commit/f579ef4) had not been reverted. The legend had retained much of its original wording. The shared button and calendar styles did, however, override the intended selection colours ([B25](#b25)). The picker now distinguishes a holiday diamond, a provisional asterisk, dotted weekends, crossed-out dates and occupied periods. The summary names the booked half. A list of holidays follows the compact legend.

The agent inspected the isolated production application in Chromium and reviewed the captures below. These ratios use resolved foreground and background colours, not just palette definitions. The browser regression checks unrounded values; the table rounds to two decimal places.

| Sample | Light | Dark |
|---|---:|---:|
| Approved / Rejected | 6.49 / 6.80 | 10.62 / 8.51 |
| Pending / Cancelled | 6.37 / 7.03 | 10.39 / 10.08 |
| Balance value on tinted card | 7.27 | 8.40 |
| Muted request metadata on hover | 6.00 | 5.81 |
| Active manager view, selected filter, checked radio label and range interior | 7.07 | 6.71 |
| Focus outline against the page beside the outcome selector | 7.57 | 9.98 |
| Normal range endpoint or selected single day | 7.90 | 9.98 |
| Hovered endpoint | 9.93 | 13.34 |
| Disabled holiday / submitting button | 5.41 / 5.49 | 5.84 / 5.81 |
| Leave type validation message | 6.47 | 9.33 |

For [QA44](#qa44), the first expanded fixture exposed four name mismatches for a partially occupied day ([B26](#b26)). After correction, `node frontend/accessibility.mjs` completed 48 scans with zero violations and 288 width checks without overflow. The script turns off touch emulation for the mouse hover test, verifies that the hover media query matches, then restores touch. Separate probes verified both complementary half-day choices, the provisional March holiday and an empty June holiday list. Date selection and Use this day left the picker open; Done and Escape dismissed it. The initial April empty-month probe used the wrong fixture: 7 April is Ougadi.

The isolated `colour19` project used fresh credentials and volumes. SQL showed two Pending, two Approved, one Rejected and one Cancelled request; Mailpit contained three messages. A deliberately held and aborted submission allowed the agent to measure the disabled button without creating a request. In `frontend`, `node --test *.test.mjs` passed 43 tests with no failures or skips before and after the change. `npm run lint -- --max-warnings 0`, `npm run typecheck`, `npm run build` and the Compose build passed. The earlier backend and real zoom results below are historical, not repeated for this visual increment. Browser coverage remains subject to [K9](#k9).

| Current screen | Light | Dark |
|---|---|---|
| Sign in | [Light](./docs/evidence/ui19-colour/light-login.png) | [Dark](./docs/evidence/ui19-colour/dark-login.png) |
| My requests | [Light](./docs/evidence/ui19-colour/light-employee.png) | [Dark](./docs/evidence/ui19-colour/dark-employee.png) |
| New request | [Light](./docs/evidence/ui19-colour/light-form.png) | [Dark](./docs/evidence/ui19-colour/dark-form.png) |
| Full-day range | [Light](./docs/evidence/ui19-colour/light-full.png) | [Dark](./docs/evidence/ui19-colour/dark-full.png) |
| Half day | [Light](./docs/evidence/ui19-colour/light-half.png) | [Dark](./docs/evidence/ui19-colour/dark-half.png) |
| Employee details | [Light](./docs/evidence/ui19-colour/light-details.png) | [Dark](./docs/evidence/ui19-colour/dark-details.png) |
| Cancellation | [Light](./docs/evidence/ui19-colour/light-cancel.png) | [Dark](./docs/evidence/ui19-colour/dark-cancel.png) |
| Pending queue | [Light](./docs/evidence/ui19-colour/light-queue.png) | [Dark](./docs/evidence/ui19-colour/dark-queue.png) |
| Decision history | [Light](./docs/evidence/ui19-colour/light-history.png) | [Dark](./docs/evidence/ui19-colour/dark-history.png) |
| Historical details | [Light](./docs/evidence/ui19-colour/light-decision.png) | [Dark](./docs/evidence/ui19-colour/dark-decision.png) |
| Review | [Light](./docs/evidence/ui19-colour/light-review.png) | [Dark](./docs/evidence/ui19-colour/dark-review.png) |
| Approval | [Light](./docs/evidence/ui19-colour/light-approve.png) | [Dark](./docs/evidence/ui19-colour/dark-approve.png) |
| Rejection | [Light](./docs/evidence/ui19-colour/light-reject.png) | [Dark](./docs/evidence/ui19-colour/dark-reject.png) |
| Partially occupied day | [Light](./docs/evidence/ui19-colour/light-occupied.png) | [Dark](./docs/evidence/ui19-colour/dark-occupied.png) |

#### Browser evidence

The following original redesign captures are retained for comparison with the [current screens](#colour-and-calendar-follow-up). The three earlier captures predate the theme selector. These are real application screens with synthetic accounts.

| Screen | Before | Light | Dark |
|---|---|---|---|
| Sign in | — | [Light](./docs/evidence/ui19/light-login.png) | [Dark](./docs/evidence/ui19/dark-login.png) |
| My requests | [Original](./docs/evidence/ui19/before-employee.png) | [Light](./docs/evidence/ui19/light-employee.png) | [Dark](./docs/evidence/ui19/dark-employee.png) |
| New request | — | [Light](./docs/evidence/ui19/light-form.png) | [Dark](./docs/evidence/ui19/dark-form.png) |
| Full-day range | — | [Light](./docs/evidence/ui19/light-full.png) | [Dark](./docs/evidence/ui19/dark-full.png) |
| Half day | — | [Light](./docs/evidence/ui19/light-half.png) | [Dark](./docs/evidence/ui19/dark-half.png) |
| Employee details | — | [Light](./docs/evidence/ui19/light-details.png) | [Dark](./docs/evidence/ui19/dark-details.png) |
| Cancellation | — | [Light](./docs/evidence/ui19/light-cancel.png) | [Dark](./docs/evidence/ui19/dark-cancel.png) |
| Pending queue | [Original](./docs/evidence/ui19/before-manager.png) | [Light](./docs/evidence/ui19/light-queue.png) | [Dark](./docs/evidence/ui19/dark-queue.png) |
| Decision history | [Original](./docs/evidence/ui19/before-history.png) | [Light](./docs/evidence/ui19/light-history.png) | [Dark](./docs/evidence/ui19/dark-history.png) |
| Historical details | — | [Light](./docs/evidence/ui19/light-decision.png) | [Dark](./docs/evidence/ui19/dark-decision.png) |
| Review | — | [Light](./docs/evidence/ui19/light-review.png) | [Dark](./docs/evidence/ui19/dark-review.png) |
| Approval | — | [Light](./docs/evidence/ui19/light-approve.png) | [Dark](./docs/evidence/ui19/dark-approve.png) |
| Rejection | — | [Light](./docs/evidence/ui19/light-reject.png) | [Dark](./docs/evidence/ui19/dark-reject.png) |

#### Results and limits

The agent used separate Chromium contexts for the two roles against Compose project `ui19dec22`. It used independent credentials and project-specific PostgreSQL and Mailpit volumes. The frontend, API and inbox were on loopback ports 13191, 18191 and 18192 respectively. The database had no published port.

| Check | Observed result |
|---|---|
| Automated accessibility and layout | Playwright 1.66.1 and axe-core 4.14.1 ran 24 states per theme. All **48 scans** completed without reported violations or rule exclusions. Each state also passed horizontal overflow checks at 320, 390, 768, 1,024, 1,280 and 1,440 CSS pixels. These checks cover the document and key containers, not every possible data length. |
| Browser zoom | Separately, a temporary Chromium extension set actual tab zoom to 200%. The viewport changed from 1,424 to 712 CSS pixels and the device pixel ratio from 1 to 2. Sign-in, both dashboards, the date picker and rejection dialog fit horizontally. The shorter overlays scrolled vertically and keyboard focus reached Done and Confirm rejection within the viewport. |
| Theme and authentication | Changing the emulated OS preference from light to dark and back changed System mode. Explicit choices survived reload, navigation and signing out and back in. No hydration error was observed. Tab, Enter and Space exercised password visibility, sign-in, sign-out and retry. Injected session errors hid protected views; a 401 returned focus to sign-in. |
| Employee and calendar | Keyboard checks covered year and status selection, empty filters, opening details, cancellation, date selection, period arrows, cleared dates, availability and holiday retries. Selecting a start, end or single date kept the picker open. Mouse, keyboard and touch emulation worked. A booked morning still allowed the afternoon. Done and Escape returned focus to the trigger. |
| Manager | Tab and Shift+Tab reached both views, the outcome selector, rows and actions. Approval and cancellation started on the safe action; rejection started on the reason. Reverse Tab wrapped within the dialogs. Blank or server-rejected reasons returned focus to the field. Escape restored the trigger. The selected outcome survived refresh and return from read-only details. |
| Feedback and recovery | Held reads exposed loading states. Injected empty lists, 503s, malformed responses and failed retries showed distinct guidance. An intercepted submission with an aborted response left focus on the uncertainty warning, disabled further submissions and produced only one outgoing attempt under repeated Enter. A confirmed approval and a subsequent queue-read failure remained distinct. |
| Contrast | From rendered colours, light/dark filter text measured 17.72:1 / 16.97:1, input borders 4.83:1 / 6.91:1 and focus outlines 7.90:1 / 8.89:1. Approval text measured 7.90:1 / 9.98:1 normally and 9.93:1 / 13.34:1 on hover. Rejection trigger hover measured 5.89:1 / 7.85:1. See [B21](#b21) for the destructive confirmation. |

**Focus guards.** The exploratory harness flagged `aria-hidden-focus` on Base UI's invisible popover guards. Inspection of the installed guard and trigger handlers showed that they forward focus across the portal. In both themes, reverse Tab reached the month controls; forward Tab traversed the grid, Clear dates and Done, then reached Refresh availability without stopping on a guard. The production scans did not reproduce the warning. No generated guard was removed and no axe rule was disabled. This is not a claim about every browser or screen reader.

**Business regression.** The agent created three full-day requests for Employee 1 and complementary half days plus a Sick request for Employee 2. Cancelling the Sick request made the manager's open approval stale (409). A rejection committed before its response was deliberately dropped. Both roles could read the saved reason. Anonymous history returned 401, wrong-role reads and a missing CSRF header returned 403, and a foreign employee detail returned 404. These checks address [K3](#k3), [K4](#k4), [K5](#k5) and [QA12](#qa12).

Independent SQL showed two Approved, two Rejected, one Pending and one Cancelled request. Annual availability for 2027 was 20 and 21.5 days respectively; both Sick balances were 15. Only decisions had manager metadata. All six request projections, all eight balance rows and the Mailpit count of four matched after restart and again after forced container recreation with volumes retained. This verifies the sample, not guaranteed email delivery ([K12](#k12)). After checking project labels and resource names, the agent removed the four isolated containers, their network, the two test volumes and the project-built images. The development database and inbox were not used.

**Regression commands.** Both locked restores and the EF model check in [Tests](#tests) passed. `dotnet build backend.tests -c Release --no-restore -p:GenerateDocumentationFile=true` had no warnings or errors. `dotnet test backend.tests --no-restore --no-build -c Release` passed 248 tests both before and after. In the frontend, `npm ci --no-audit --prefer-offline`, `node --test *.test.mjs` (41 before, 43 after), `npm run lint -- --max-warnings 0`, `npm run typecheck` and `npm run build` passed. Neither suite had failures or skips. Both production images built. The existing ESLint 9 deprecation warning was not a lint failure.

#### Running the accessibility regression

For the full mutating sequence, follow the [current browser procedure](#q20-journeys) instead of manually preparing records in step 2.

The [browser script](./frontend/accessibility.mjs) supplements manual testing ([D33](#d33), [K9](#k9)). Playwright drives focus, touch and viewport changes; axe scans the rendered states. Both are pinned development dependencies, not runtime UI libraries. The script does not submit or decide leave. It uses real sign-in and sign-out, intercepts selected failures and empty reads, and fixes the browser date to 22 December 2026 for deterministic calendar navigation. It does not change the server clock.

1. Use a separate Compose project, a separate environment file with fresh credentials, and a port override replacing the default bindings. Set `FRONTEND_ORIGIN=http://localhost:13191`, `NEXT_PUBLIC_API_BASE_URL=http://localhost:18191` and publish only `127.0.0.1:13191:3000`, `127.0.0.1:18191:8080` and `127.0.0.1:18192:8025`. Rebuild the frontend with that API URL. Do not point the browser at the development project.
2. Prepare Employee 1 with a Pending, an Approved and a Rejected request. The recorded run used 11–13 January 2027 (Rejected, Approved, Pending respectively), with 5–6 January available. The updated range check needs 4–6 January available. To reproduce all four badges and the occupied half, use 7 January AM (Approved), 11 January (Rejected), 12 January (Cancelled) and 13 January (Pending) in 2027. If these fixture dates are past the business date, use an isolated historical snapshot or create equivalent requests on later eligible dates. The assessment allocation window still applies.
3. From `frontend`, after `npm ci`, run `npx playwright install chromium`. Supply the isolated demo password through `UI19_PASSWORD` in the test process and run `node accessibility.mjs`. Optionally set `UI19_CHROMIUM` to the installed full Chromium executable and `UI19_SCREENSHOTS` to a fresh capture directory. Do not overwrite historical evidence. The separate mutation, SQL, Mailpit, contrast and real tab-zoom observations above are not all repeated by this script.

### Final frontend coverage audit

**22 December 2026, Mauritius · [#19](https://github.com/aspyring/leave/issues/19).** The agent checked the accepted colour revision (`741cd99`), corrected [B27](#b27) in `6c096a0` and retained the [browser journeys](./frontend/journeys.mjs) in `6585a26`. **66 Pass, 0 Fail and 4 Not Tested** across the rows below. The tables cover the delivered screens, not all permutations of data, devices or errors. The result is for the stated scenario after retest. “Prior” identifies reused browser observations, not a fresh run. No API or unit test alone earns a browser pass.

**Evidence key.** A = final [accessibility script](./frontend/accessibility.mjs); J = final [journeys](./frontend/journeys.mjs); P = additional agent Playwright probes on the same build, with observations recorded in the rows; S = [independent SQL and inbox checks](#audit19-results). “Injected” means the browser intercepted a response or network failure, not that the service itself failed. For the earlier visual samples see [browser evidence](#browser-evidence) and the [colour review](#colour-and-calendar-follow-up).

#### Entry, sessions and appearance

Covers [FR-01](#fr-01), [NFR-04](#nfr-04), [NFR-06](#nfr-06), [D61](#d61), [K3](#k3), [QA10](#qa10), [QA34](#qa34), [QA44](#qa44), [QA46](#qa46) and [QA48](#qa48).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| Guest and protected routes | Require login before showing private data | The root opened sign-in and both protected routes redirected guests | Chromium navigation | P and prior [routing](#issue-12-frontend-authentication-verification) | Pass |
| Email and password | Explain missing or malformed values and focus the first error | Empty submission focused email. Invalid email and a 1,025-character password showed separate errors | Keyboard and field input | A, P | Pass |
| Show and hide password | Toggle masking without submitting | Space revealed the password. The agent toggled it again before sign-in | Keyboard | A, login | Pass |
| Incorrect credentials | Show a generic error and allow retry | A real wrong password showed the generic error. After an injected 401 the error took focus and retry succeeded | Real and injected login | P, A | Pass |
| Sign in and reload | Show progress, avoid duplicates and open the correct home | Both employees and the manager reached their own home. Held login sent one POST under repeated Enter and reload retained identity | Chromium and prior delayed response | J, A and [authentication](#issue-12-frontend-authentication-verification) | Pass |
| Wrong role route | Do not show the other role's controls | Employee visiting manager returned to employee and vice versa | Direct navigation | P | Pass |
| Session check and Retry | Hide private content until identity is known | Delayed checks showed progress. Failed checks hid the dashboard and Retry restored the focused queue heading | Injected reads | A and prior [authentication](#issue-12-frontend-authentication-verification) | Pass |
| Loss of session | Return to sign-in with an explanation | Clearing cookies then refreshing removed private data. An injected queue 401 focused Sign in | Cookie removal and injected read | P, A | Pass |
| Natural one-hour expiry | Revalidate on the next visible check | No uninterrupted hour elapsed in Chromium. Exact expiry is API evidence only | Not run in browser | [Expiry boundary](#issue-12-frontend-authentication-verification) | Not Tested |
| Second tab replaces employee | Discard the old form and rows even for the same role | After the second tab switched accounts, the resumed first tab showed request 6, not 4 or the open form | Shared cookies and dispatched visibility event | J | Pass |
| Second tab signs out or switches role | Remove the old dashboard after revalidation | The resumed tab showed session loss. The candidate previously saw login after a manager switch | Two tabs | J and [candidate observation](#candidate-manual-qa---multi-tab-authentication) | Pass |
| Sign out and retry | Do not promise logout on failure | A 503 focused the warning. Retry returned to sign-in with the theme intact | Injected failure then real logout | A | Pass |
| System appearance | Follow OS changes while System is selected | Light changed to dark and back without reload | Emulated OS changes | A | Pass |
| Explicit Light and Dark | Retain the choice through reload and sign-out | Both selections persisted. No hydration error was reported | Keyboard, reload and logout | A | Pass |
| Focus and status colours | Show visible focus and distinguish outcomes without colour alone | Filter outlines measured 7.57:1 and 9.98:1. Four named badges had distinct fills in each theme | Computed paint and keyboard | A | Pass |
| Responsive screens and dialogs | Keep controls within the viewport | No measured horizontal overflow in 288 samples. Earlier 200% zoom reached Done and Confirm rejection | Viewport checks and prior real zoom | A and [zoom evidence](#results-and-limits) | Pass |
| Other browsers and assistive technology | Check equivalent navigation and announcements | The agent did not test Firefox, Safari, physical touch devices or screen readers | Not run | Chromium and emulated touch only | Not Tested |

#### Employee home and request details

Covers [FR-03](#fr-03), [FR-06](#fr-06), [FR-08](#fr-08), [R4](#r4), [R7](#r7), [R13](#r13), [R15](#r15), [D62](#d62), [K7](#k7), [QA15](#qa15), [QA19](#qa19) and [QA38](#qa38).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| My requests and Refresh | Distinguish loading, no records and bad data | A held list showed loading. Empty data showed No requests yet. Malformed data gave a read error and Refresh recovered | Real and injected reads | A, J, P | Pass |
| Request status and All | Filter personal requests independently of balance year | Pending, Approved, Rejected and Cancelled returned only 4, 1, 2 and 3 respectively. All restored the list and the selected year stayed put | Keyboard and row checks | A, P | Pass |
| Empty filter | Distinguish no matches from no saved requests | An empty status selection gave filter-specific feedback | Prior keyboard check | [Employee checks](#results-and-limits) | Pass |
| Balance year | Keep both categories separate across years | 2026 showed 22 Annual and 15 Sick. Selecting 2027 showed the reserved balance and did not filter history | Keyboard and SQL | A, J, S | Pass |
| Balance error and Retry balances | Do not display a failed read as zero | After a 503, retry restored the 2027 group and focused it | Injected read and keyboard | A | Pass |
| Open row and My requests | Show saved dates, charge and status, then preserve the filter | Each row reopened the correct outcome. Only Pending exposed Cancel request. The filter survived return | Keyboard and detail reads | A, P | Pass |
| Failed detail and Refresh | Withhold actions until a successful read | A 503 on request 4 hid cancellation. Refresh restored it | Injected read | J | Pass |
| Keep request and Escape | Prefer the safe choice and dismiss without cancelling | Keep request received focus. Escape returned to the trigger and Keep allowed reopening | Keyboard | A, J | Pass |
| Confirm cancellation | Return the stored charge once and remove the action | Request 3 became Cancelled. Annual rose from 18.5 to 19.5 and no decision metadata was recorded | Real confirmation and SQL | J, S | Pass |
| Decision wins before cancellation | Show the saved decision rather than retrying withdrawal | Earlier manager-first races returned Approved or Rejected, explained the outcome and removed Cancel request | Prior browser race | [Stale actions](#issue-15-cancellation-verification) | Pass |
| Interrupted cancellation | Do not infer success or retry blindly | Aborted write and failed recovery hid actions until Refresh. Earlier lost committed receipt reloaded Cancelled without a success toast | Injected failures | P and prior [recovery](#issue-15-cancellation-verification) | Pass |
| Employee details after decision | Show the saved manager, local time and rejection reason only where relevant | Approval showed manager 3, 05:49 Mauritius and no reason. Both owners read the complete saved rejection text | Fresh reads and SQL | J, P, S | Pass |
| Pending edit | Excluded from delivery | No editor exists under [D63](#d63). This does not pass [QA23](#qa23) or the editing part of [QA24](#qa24) | Not run | [FR-11](#fr-11), [R11](#r11) | Not Tested |

#### New request and calendar

Covers [FR-02](#fr-02), [FR-07](#fr-07), [FR-09](#fr-09), [FR-12](#fr-12), [R3](#r3), [R5](#r5), [R6](#r6), [R9](#r9), [R10](#r10), [R16](#r16), [R17](#r17), [R20](#r20), [K4](#k4), [K6](#k6), [QA1](#qa1), [QA7](#qa7), [QA16](#qa16)–[QA18](#qa18), [QA21](#qa21), [QA22](#qa22), [QA25](#qa25), [QA36](#qa36), [QA37](#qa37) and [QA40](#qa40).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| New request and Submit request | Require type and dates | Blank submission focused type and kept its error through mode change. Annual and Sick both saved | Keyboard and real submissions | A, J | Pass |
| Full day and Half day | Keep compatible single dates without hidden charges | 12 January changed from one day to 0.5 with Morning and back to one. Earlier checks covered clearing incompatible ranges | Radio controls | P and [half days](#half-day-verification) | Pass |
| Month and year selectors, previous and next | Navigate only within the supported window | Reverse Tab reached both arrows and both selectors. Years were 2026 and 2027 with outer arrows disabled at the bounds | Keyboard and disabled states | J, P | Pass |
| Date grid and dismissal | Allow exploration without closing on selection | Arrows, PageDown, click and tap kept the grid open. Tab beyond Done reached Refresh availability | Keyboard, mouse and touch | A | Pass |
| Use this day and Done | Complete one day explicitly then close | Tab reached Clear dates then Use this day. Enter twice completed one day and dismissed the picker | Keyboard | J, P | Pass |
| Clear dates and Escape | Clear the value explicitly and preserve selection on dismissal | Clear returned Choose dates. Escape after browsing retained the two-day estimate and returned focus to the trigger | Keyboard | A, J | Pass |
| Range order | Never send reversed bounds | Choosing 29 then 24 December displayed 24–29 December | Keyboard | P | Pass |
| Past date and midnight | Block yesterday using Mauritius time | 21 December was disabled. A valid 22 December became past when the mounted form resumed at 20:00 UTC in a Los Angeles browser | Browser clock and visibility event | J | Pass |
| Cross-year range | Reject before sending | 31 December to 4 January showed same-year guidance. Submit focused dates and sent no POST | Browser request counter | J, P | Pass |
| Zero working days | Reject holiday-only and weekend-only periods | Christmas alone and 26–27 December showed no working days. Christmas and Saturday were disabled in half-day mode | Date grid and feedback | J | Pass |
| Inclusive working days | Exclude weekends and holidays once | 24–28 December previewed two. Friday to Monday previously saved two across both roles | Browser preview and prior submission | P and [working days](#issue-18-working-day-consistency) | Pass |
| Provisional holiday | Identify and exclude the provisional date | March showed provisional Eid-Ul-Fitr. 9–11 March previewed two days. Earlier 10–15 March saved two | Dropdown and prior submission | J and [holiday range](#half-day-verification) | Pass |
| Holiday read failure and both Retry holidays buttons | Do not invent an estimate. Restore the correct year | Form retry retained focus on dates. Calendar retry restored New Year. Earlier failed reads hid estimates and still allowed server validation | Injected reads | A, J and [holiday recovery](#half-day-verification) | Pass |
| Booking failure and Refresh availability | Distinguish unknown from free | Failed bookings showed unavailable. Refresh removed the warning and reloaded the snapshot | Injected read | J | Pass |
| Selected range and unavailable colours | Keep endpoints, interior and disabled dates legible | Hovered end measured 9.93:1 light and 13.34:1 dark. Interior measured 7.07:1 and 6.71:1. Disabled dates measured 5.41:1 and 5.84:1 | Resolved colours and mouse hover | A | Pass |
| Full-day submission | Reserve the displayed charge and return to the saved year | Three January full days saved as Pending at one day each. Annual dropped from 21.5 to 18.5 | Browser POST and list | J, S | Pass |
| Half-day period | Require an explicit AM or PM choice | Missing choice showed Select a period. Morning previewed and saved 0.5 | Submit and radio controls | J | Pass |
| Complementary halves | Permit opposite periods across types, not the same half twice | On 8 January Annual AM disabled Morning. Sick PM saved another 0.5. Both together disabled the date | Browser and SQL | J, S | Pass |
| Active overlap and released dates | Check the entire inclusive range and free terminal dates | 6–8 January conflicted with the seventh. Approved and Pending blocked full days. Rejected and Cancelled dates were selectable | Grid and preview | J, P | Pass |
| Stale booking | Recheck on the server | Earlier stale submission produced 409. Refresh after release enabled selection | Prior browser race | [Availability](#half-day-verification) | Pass |
| Insufficient balance | Warn and honour the API refusal | 4–29 January exceeded Sick allowance. The server error appeared and history stayed empty. Earlier half-day checks used the last 0.5 and refused another | Real browser submission | J and [half days](#half-day-verification) | Pass |
| Late read | Ignore superseded results | A held list returned 401 after navigation without replacing the form. An earlier late holiday response left the selected year intact | Injected timing | J and [calendar evidence](#half-day-verification) | Pass |
| Unconfirmed submission | Prevent repeated writes and allow reconciliation | Aborting the POST left Submit disabled after repeated Enter, with one attempt. A previously dropped 201 was found in My requests | Injected interruption | J and [earlier submission](#issue-13-employee-frontend-verification) | Pass |

#### Manager review, history and notifications

Covers [FR-04](#fr-04), [FR-05](#fr-05), [FR-10](#fr-10), [FR-13](#fr-13), [R1](#r1), [R2](#r2), [R8](#r8), [R12](#r12), [R14](#r14), [R19](#r19), [R21](#r21), [R22](#r22), [K5](#k5), [K12](#k12), [QA2](#qa2), [QA3](#qa3), [QA8](#qa8), [QA12](#qa12)–[QA14](#qa14), [QA47](#qa47) and [QA50](#qa50)–[QA55](#qa55).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| Pending requests and Refresh | Show shared work oldest first and distinguish loading, empty and failure | The queue showed 4 then 5 from different employees. Held and empty reads gave separate messages. Failed reads recovered on Refresh | Real and injected reads | A, J, P | Pass |
| Review and return | Require a current Pending snapshot | A 404 hid decisions. Refresh restored review and Pending requests returned to the queue | Injected detail and keyboard | P | Pass |
| Approve, Reject, Cancel and Escape | Contain focus and permit a safe exit | Approval started on Cancel, rejection on the reason. Reverse Tab wrapped to confirmation. Escape restored each trigger and Cancel dismissed approval | Keyboard | A, J | Pass |
| Confirm approval | Record the decision without charging twice | Request 1 showed approval feedback and a saved Morning charge of 0.5. The final balance matched one charge | Real decision and SQL | J, P, S | Pass |
| Stale approval | Refuse a cancelled revision | Confirmation after cancellation warned that the item had changed. Request 3 stayed Cancelled with no email | Two contexts and SQL | J, S | Pass |
| Rejection reason | Require substantive text and retain focus on errors | Blank and whitespace failed. Blank returned focus to the field. Earlier server validation also returned focus | Keyboard and prior injected error | A, P and [feedback](#results-and-limits) | Pass |
| Long name and reason | Keep text and actions inside the dialog and details | After [B27](#b27), a 120-character name and 1,215-character reason fitted sampled queue, dialog, history and owner views | Browser width assertions | J, 320/768/1,280 pixels | Pass |
| Confirm rejection | Trim the reason and release the reservation | Request 2 showed rejection feedback. Annual rose from 19.5 to 20.5. The complete trimmed reason reached the owner | Real decision and SQL | J, S | Pass |
| Unconfirmed decision and failed refresh | Do not replay or silently discard a same-version draft | Aborted rejection and queue 503 showed separate errors. Refresh and reopening 4 restored the draft | Injected write and read failures | P | Pass |
| Lost committed receipt | Warn even if the write actually succeeded | After the real 200 for request 6 was dropped, history and employee detail showed Rejected. Sick returned to 15 | Intercepted response after commit | J, S | Pass |
| Confirmed decision then failed read | Keep success distinct from a refresh error | An earlier confirmed approval remained distinguishable from a failed queue read | Prior browser injection | [Feedback](#results-and-limits) | Pass |
| Decision history and Outcome | Show decisions newest first and filter locally | All showed 6, 2, 1. Approved showed one and Rejected two. Pending and Cancelled were absent | Real list and keyboard | A, P | Pass |
| History loading, empty, error and Refresh | Distinguish empty history from no matches or a failed read | Held and empty responses showed separate states. A 503 recovered with Rejected retained. Earlier checks distinguished an empty filter | Injected reads and prior browser | A and [history](#manager-history-verification) | Pass |
| Open decision and Back to history | Show read-only details and restore the filter | No Approve or Reject appeared. The saved manager, time and period were visible. Back retained Rejected and Refresh returned to the list | Keyboard and article inspection | A, J, P | Pass |
| Mailpit recipients and content | Notify only the owner on decisions | Three decisions yielded three single-recipient messages. Rejections preserved the long plain text and encoded HTML. Cancellation and stale approval added none | Real UI writes and Mailpit API | J, S | Pass |
| Email links | Require sign-in and show the saved outcome | Both links opened a protected route in fresh contexts. After sign-in each owner saw the correct decision | Prior browser navigation | [Email checks](#decision-email-verification) | Pass |
| Decision screen during delivery failure | Do not reverse a committed outcome | Prior offline browser fetches completed and four decisions were not replayed. Those timings do not establish what the manager saw on screen | No confirmed UI observation during outage | [Service evidence](#decision-email-verification) | Not Tested |

<a name="audit19-results"></a>
#### Final regression evidence

- **Environment.** The agent used the production builds in Compose project `audit19`, the [isolated ports](#running-the-accessibility-regression), fresh credentials and separate database and Mailpit volumes. After the targeted retest the agent started the final run with empty volumes. After recording results and checking project labels, the agent removed only the audit containers, network, volumes and project images. The normal stack remained running.
- **Repeatability.** For this dated fixture use 22 December 2026 in Mauritius, an empty isolated stack with fresh request sequences and the [browser setup](#running-the-accessibility-regression). Before the first sign-in, set the synthetic second employee's display name to 120 consecutive capital Z characters in the isolated database. From the frontend directory run `node journeys.mjs` **instead of** manually preparing requests, then `node accessibility.mjs`. The first script changes data and depends on these dates, IDs and allocations. Do not run it against existing records. The rollover probe advances only the mounted browser form. Other dates require an equivalent isolated clock or revised fixtures, not a change to production rules.
- **Execution.** The final journey run stopped at an ambiguous selector because the form and calendar both offered Retry holidays. The agent scoped the selector to the dialog and reran the affected final section successfully against the same fixtures, without replaying writes. The corrected script was therefore verified in sections, not in a second uninterrupted run. The accessibility run completed with **48 scans, zero findings and 288 width checks** across six widths in both themes. Keyboard traversal and direct control activation are distinct: pressing Enter on a targeted locator does not by itself prove Tab order.
- **SQL.** Independent reads of `leave_requests` showed Approved (#1), Rejected (#2 and #6), Cancelled (#3) and Pending (#4 and #5). Only the three decisions had manager 3 and a decision timestamp. Both rejection reasons were 1,215 characters. Pending versions were 1 and all terminal versions were 2. All eight `leave_balances` rows matched: 2026 remained 22/15 for each employee. In 2027 Employee 1 had 20.5 Annual (22 − 0.5 − 1), Employee 2 had 21.5 (22 − 0.5) and both had 15 Sick.
- **Inbox.** Mailpit's message list and individual message endpoints showed 1 and 2 for Employee 1 and 6 for Employee 2, one recipient each. Both rejected messages contained the unbroken 1,200-character segment in plain text and encoded the angle brackets and ampersand in HTML. This is local capture, not proof of external delivery.
- **Other layers.** `node --test *.test.mjs` passed 43 tests with no failures or skips (balances, calendar keys, working days, availability and saved response validation). `npm run lint -- --max-warnings 0`, `npm run typecheck`, `npm run build` and the Compose builds passed. No backend code changed. The [previous 248 backend passes](#results-and-limits) were reused, not rerun or counted as UI tests. Direct access denials, forged payloads, exact token expiry, [R18](#r18) locking, rollback and delivery fault injection remain separate service evidence, including [QA4](#qa4), [QA5](#qa5), [QA11](#qa11), [QA20](#qa20), [QA29](#qa29), [QA35](#qa35) and [QA39](#qa39). [QA43](#qa43) load testing and candidate sign-off remain outstanding.

---

## 10. Defects, fixes and retests

The agent did not reproduce any new defect in the mandatory workflow at [74b97ea](https://github.com/aspyring/leave/commit/74b97ea) during the [regression](#mandatory-mvp-regression). [B1](#b1)–[B9](#b9) below are historical fixes and retests. Missing self-review evidence and incomplete handover records are disclosed in [section 8](#8-task-tracking-and-evidence) and [section 11](#11-status-and-limitations), not counted as product fixes.

| Defect and check | Observed problem | Fix and retest | Status |
|---|---|---|---|
| <a name="b1"></a>B1<br>[QA10](#qa10) | During development, the Model–View–Controller (MVC) framework rejected validation attributes on the initial positional login DTO. | Use an explicit request class with property validation ([`08fb2ca`](https://github.com/aspyring/leave/commit/08fb2ca)).<br>**Retest:** Login, invalid input and generic failures passed. | Fixed before commit |
| <a name="b2"></a>B2<br>[QA45](#qa45) | Wrong-role response in the test host lacked a ProblemDetails body. | Register the API problem writer before MVC; write auth rejections explicitly and mark the probe as an API controller ([`025e105`](https://github.com/aspyring/leave/commit/025e105)).<br>**Retest:** Wrong-role 403 has a sanitised body and correlation ID. | Fixed and retested |
| <a name="b3"></a>B3<br>[QA33](#qa33) | During [#9](https://github.com/aspyring/leave/issues/9) development, a qualified type reference in the new submission test resolved to the wrong namespace and failed compilation. | Import the authentication namespace and use the DTO name ([`bad5330`](https://github.com/aspyring/leave/commit/bad5330)).<br>**Retest:** Focused read/submission tests and the full Release suite passed. | Fixed before commit |
| <a name="b4"></a>B4<br>[QA45](#qa45) | A test trigger echoed a dummy rejection reason in an exception. EF update diagnostics logged it despite a safe HTTP 500. | Filter the EF Update category; keep the central handler’s exception type and trace ID ([`a27f60c`](https://github.com/aspyring/leave/commit/a27f60c)).<br>**Retest:** Failure injection retested: no reason in application logs or response; trace matched, row unchanged, subsequent decision succeeded. | Fixed and retested |
| <a name="b5"></a>B5<br>[QA30](#qa30) | Disabling the password input during login dropped keyboard focus on connectivity failure. | Keep fields read-only while pending and disable submission ([`801997a`](https://github.com/aspyring/leave/commit/801997a)).<br>**Retest:** After an aborted POST, password retained focus; Enter retried once despite repeated Enter during the delay. | Fixed and retested |
| <a name="b6"></a>B6<br>[QA40](#qa40) | The implicit Intl clock ignored Playwright’s fixed date; an intended negative test saved a dummy request against the real date. | Pass an explicit Date to formatToParts ([`27d320f`](https://github.com/aspyring/leave/commit/27d320f)).<br>**Retest:** Previous Mauritius day blocked, current day reached interception. Testability issue, not evidence of a live date shift. | Retested |
| <a name="b7"></a>B7<br>[QA44](#qa44), [QA47](#qa47) | Failed submission could leave focus on the document after disabling submit. Chrome also requested a missing favicon. | Focus persistent alert and provide app icon ([`27d320f`](https://github.com/aspyring/leave/commit/27d320f)).<br>**Retest:** Alert focused, Tab reached My requests, Enter returned to list. No favicon 404. | Retested |
| <a name="b8"></a>B8<br>[QA44](#qa44) | Reject trigger text contrast measured 4.01:1 normally and 3.31:1 on hover; the 1 px label gap let the textarea focus outline touch the text. | Use darker rose text and a block label ([`0b5a689`](https://github.com/aspyring/leave/commit/0b5a689)).<br>**Retest:** Chrome computed colours composited in canvas: 8.00:1 normally, 6.68:1 on hover. Gap 8 px; keyboard focus and both journeys retested. | Fixed and retested |
| <a name="b9"></a>B9<br>[QA47](#qa47) | After a lost response, recovery said an already cancelled request could not be cancelled. | Report the saved Cancelled status and that no further action is needed ([`14b476e`](https://github.com/aspyring/leave/commit/14b476e)).<br>**Retest:** The agent discarded the response for `#8` after the database committed the cancellation. A fresh GET showed the corrected message. | Fixed and retested |
| <a name="b10"></a>B10<br>[QA47](#qa47) | At zero availability, a request for one day displayed “1 days”. | The API now formats each amount independently. The agent checked the lifecycle assertion and browser response: “Requested: 1 day. Available: 0 days.” See [balance evidence](#leave-balance-verification). | Fixed and retested |
| <a name="b11"></a>B11<br>[QA27](#qa27) | With a conflicting holiday name, startup stopped but the generic database error suggested checking connectivity. | Report a calendar conflict without printing the stored value. The [restart test](./backend.tests/PublicHolidaySchemaTests.cs) verified the specific message and the unchanged row. | Fixed and retested |
| <a name="b12"></a>B12<br>[QA22](#qa22), [QA36](#qa36) | For Saturday 1 January 2028 the form reported no working days, while the API rejected the unsupported year. | Both [preview and submission](./frontend/src/components/leave-form.tsx) now check coverage after date bounds but before weekends. The [regression test](./frontend/working-days.test.mjs) passed. Chromium showed the year error and focused the start date for 1 and 3 January 2028. Sunday 7 March 2027 still focused the end date with the zero-day error. | Fixed and retested |
| <a name="b13"></a>B13<br>[QA30](#qa30), [QA44](#qa44) | In Chromium, focus a date, press an arrow and then Enter to start a range. The arrow left focus behind and the selection moved it to the popup instead of keeping it in the grid. | The [Base Nova calendar](./frontend/src/components/ui/calendar.tsx) now attaches its focus ref to the button and keeps the same root component across selections. On retest, Enter on 9 March 2027, three right arrows and Space selected 9–12 March. Escape returned focus to the trigger. | Fixed and retested |
| <a name="b14"></a>B14<br>[QA25](#qa25), [QA30](#qa30) | The candidate reported that selecting a half-day date, completing a range or choosing **Use this day** dismissed the calendar before the selection could be reviewed. | On 21 December 2026 the agent removed the three automatic close calls from the [date picker](./frontend/src/components/leave-date-picker.tsx). Playwright confirmed that all three paths kept the calendar open. **Done**, Escape and an outside click dismissed it without losing the chosen dates. | Fixed and retested |
| <a name="b15"></a>B15<br>[QA54](#qa54) | With Mailpit stopped, native name resolution outlasted the SMTP connection token. Two successful rejection calls took 3,554 and 3,331 ms. | Bound the wait for resolution before connecting and observe late lookup faults without scheduling a send. With Mailpit still stopped, the rebuilt API logged timeouts and returned 200 in 1,146 and 1,018 ms. New messages were captured after recovery. | Fixed and retested |
| <a name="b16"></a>B16<br>[QA12](#qa12) | In [#47](https://github.com/aspyring/leave/issues/47), the candidate spotted that leave details shifted between Approved and Rejected rows. Each row sized its own status column. | Reserve consistent desktop widths for the status and arrow. In Playwright with synthetic responses, the 7 px offset fell to zero. Pending and history rows aligned at 768 and 1024 px and stacked without overflow at 390 px. | Fixed and retested |
| <a name="b17"></a>B17<br>[QA30](#qa30) | Submit a blank form and change duration. Clearing the entire error object removed the still-required leave type warning. | Clear only dependent errors. Switching to Half day after an invalid submission retained the leave type error in both themes. | Fixed and retested |
| <a name="b18"></a>B18<br>[QA44](#qa44) | Fail the holiday read twice and activate Retry holidays. The button unmounted and focus fell to the body rather than staying near the dates. | Focus the stable date trigger or, within the picker, the summary. Repeated failure retained local focus and a successful retry restored the data. Balance retries also retained a focus target. | Fixed and retested |
| <a name="b19"></a>B19<br>[QA12](#qa12) | Select Rejected and refresh. The remounted snapshot reset the filter to All instead of retaining the choice. | Keep the outcome above the replaceable read. Rejected persisted after refresh, a failed read followed by recovery, and returning from details. | Fixed and retested |
| <a name="b20"></a>B20<br>[QA44](#qa44) | The Outcome selector used a decorative divider as its boundary. It measured 1.26:1 on white, below the selected 3:1 target. | Use the shared input token. The rendered light and dark boundaries measured 4.83:1 and 6.91:1. | Fixed and retested |
| <a name="b21"></a>B21<br>[QA44](#qa44) | Hover Confirm rejection. White text over the translucent red fill measured 4.495:1, just below 4.5:1 without rounding. | Give destructive confirmations opaque foreground, background and hover tokens. Rejection confirmation measured 6.47:1 normally and 8.31:1 hovered in light mode, 10.48:1 and 13.75:1 in dark mode. | Fixed and retested |
| <a name="b22"></a>B22<br>[QA44](#qa44) | The first live calendar scan flagged a mismatch between visible digits and the default English ordinal in the accessible name. | Use British full dates in Mauritius time with the same numeral, retaining selection, holiday and booking information. Both calendar modes passed the subsequent scans. | Fixed and retested |
| <a name="b23"></a>B23<br>[QA30](#qa30) | Activate Sign in with invalid credentials or Sign out with a failed response. Disabling the active button left focus on the body. | When focus was released, focus the persistent alert without moving focus from an active input. Keyboard retests reached both alerts and the next retry in both themes. | Fixed and retested |
| <a name="b24"></a>B24<br>[QA44](#qa44) | Force session verification to fail. The fallback replaced the page without a level-one heading, causing an axe finding in both themes. | Give the checking and unavailable views a heading. The repeated failure and retry journeys passed; neither final scan reported the missing heading. | Fixed and retested |
| <a name="b25"></a>B25<br>[QA44](#qa44) | Select 4–6 January and hover the end in dark mode. The ghost hover replaced the fill but retained dark text ([original](./docs/evidence/ui19-colour/before-dark-hover.png), 1.34:1). The calendar also painted the interior grey. | Use the filled button variant for selected endpoints and an explicit Indigo interior. The [retest](#colour-and-calendar-follow-up) measured 13.34:1 on dark hover and 9.93:1 on light hover. The keyboard and touch journeys still passed. | Fixed and retested |
| <a name="b26"></a>B26<br>[QA44](#qa44) | With a morning booked, both modes in both themes concatenated the visible number and AM while the accessible name used only the long period. The original empty-period fixture had not exposed this case. | Separate the marker from the number and include the abbreviation, spoken period and full date in the name. The AM matrix and separate PM checks passed, including selection of the free period. | Fixed and retested |
| <a name="b27"></a>B27<br>[QA44](#qa44), [QA47](#qa47) | On 22 December, entering 1,200 consecutive letters in Reject made a 320-pixel dialog scroll across 11,538 pixels. The content-sized textarea forced its grid item beyond the dialog. | Let the [reason wrapper](./frontend/src/components/decision-dialog.tsx) shrink without limiting the text. The [browser retest](#audit19-results) found no horizontal overflow at 320, 768 or 1,280 pixels. The manager confirmed rejection and the owner read the full reason. | Fixed and retested |
| <a name="b28"></a>B28<br>[QA48](#qa48), [FR-01](#fr-01), [K3.8](#k3-8) | Open an employee form. In a second tab sign out and sign in as manager before the first tab rechecks. The first tab accepted the next successful identity check and opened the manager queue instead of sign-in. The old employee form was removed. | The [session provider](./frontend/src/components/auth-provider.tsx) now distinguishes a change of role from same-role replacement. It clears the local view, not the shared cookie. The [two-tab retest](#q20-journeys) showed sign-in and a working manager refresh. | Fixed and retested |

---

## 11. Status and limitations

The [final regression](#qa20-final) covered submission, approval, rejection, cancellation and retrieval of saved outcomes. The [setup guide](#infrastructure-verification) and [agent regression](#mandatory-mvp-regression) describe the automated and direct checks. I separately confirmed [persistence, a change of role across browser tabs and the eleven-point notification review](#candidate-performed-manual-qa). The remaining manual checks and final handover are still open.

| Area | Status | Notes |
|---|---|---|
| Authentication | Verified locally | [API](#issue-8-authentication-verification) and [#12 evidence](#issue-12-frontend-authentication-verification): sign-in, restoration, role navigation, failure recovery and sign-out. |
| Request and decision workflow | Verified locally by automation | Both browser journeys, competing managers, ambiguous writes and retained records after restart. See [#14 evidence](#issue-14-manager-frontend-verification). |
| Access rules | Backend verified | Role and ownership checks, pending-only manager review and manager eligibility rechecks. See [#10 evidence](#issue-10-manager-endpoint-verification). |
| [Decision email](#fr-13) | Verified locally | [Approval, rejection and outage evidence](#decision-email-verification). The dashboard remains authoritative. |
| [Manager history](#fr-10) | Verified locally | [#47](https://github.com/aspyring/leave/issues/47) [history verification](#manager-history-verification). |
| Frontend screens | [Redesign verified locally](#frontend-accessibility-verification) | [Employee](#issue-13-employee-frontend-verification) and [manager](#issue-14-manager-frontend-verification) views. [Cancellation](#issue-15-cancellation-verification) verified. [Decision metadata](#issue-16-decision-metadata-verification) verified. [Working-day consistency](#issue-18-working-day-consistency) verified. [Balances](#leave-balance-verification) verified for [#17](https://github.com/aspyring/leave/issues/17). |
| Docker Compose startup | Verified locally | Clean clone verified on default loopback ports; see [setup evidence](#clean-checkout-verification). |
| Migrations and sample data | Verified locally | [Balance migration and reconciliation](#leave-balance-verification), core PostgreSQL schema, startup migration, and repeatable demo account and leave-type seeding. See [issue #7 database verification](#issue-7-database-verification). |
| Public holidays | Verified locally | [Both years, API, browser and upgrade evidence](#public-holiday-verification). Eid-Ul-Fitr in 2027 is [provisional](#d53). |
| Half days and date picker | Verified locally | [Period selection, fractional charges, both roles and accessibility samples](#half-day-verification). |
| [Local performance](#nfr-11) | Met the local targets | See the [ten-user measurements](#q20-performance). These are not production capacity estimates. |

**Scope and evidence to reconcile before submission**

- The planning answers describe the intended product. The application excludes weekends and public holidays from new leave charges and tracks balances, including single-date half days, but does not support editing. Managers can filter shared decisions by outcome but cannot search by employee. See [FR-08](#fr-08), [FR-09](#fr-09), [FR-10](#fr-10), [FR-11](#fr-11) and [FR-12](#fr-12).
- [NFR-10](#nfr-10) and [D33](#d33) describe manual frontend QA. Later evidence also records retained Playwright checks and automated calculation tests. These supplement rather than replace the candidate’s manual checks.
- The original **Partial** observations remain historical. The [current assessment](#qa20-final) separates the excluded cases in [QA24](#qa24) and records the unmet evidence criteria in [QA31](#qa31) and [QA32](#qa32). Their observations identify the remaining checks. The later [QA44](#qa44) update preserves the earlier partial finding. The dated [scope decision](#d63) supersedes the earlier edit proposal. The matrix links to scope and current limitations instead.
- [QA40](#qa40) was partial in the earlier decision check and passed in the later regression using separate controlled clocks. That is not evidence of a single synchronised browser and server run.
- Approval of the design is distinct from checking the final implementation against it. The final diagram review, explicit pull request self-review, board evidence and actual hours remain outstanding.

### Known limitations

- **Leave balances.** The fixed 2026 and 2027 allocations do not roll forward. After 2027 no future leave can be submitted until another year is approved and provisioned ([D50](#d50)). The [upgrade procedure](#upgrading-an-existing-database) explains when inconsistent data blocks startup. Displayed amounts can change between refresh and submission. See the [statutory limitations](#a1).
- Overlap protection depends on every application writer acquiring the same employee lock before reading or changing leave state. Direct SQL writes can bypass business rules. Sustained lock contention can exceed the existing three-second command timeout ([K4.1](#k4-1)); clients should check the saved list before resubmitting after an uncertain failure.
- The self-issued JWT is an assessment choice ([K3.1](#k3-1)); Microsoft [recommends standards-based OAuth/OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) for production authentication through a dedicated identity provider (OpenID Connect, or OIDC, on top of OAuth). The local HTTP exception and shared demo password are not for production; login throttling and stronger account protections are deferred ([K3.2](#k3-2), [K3.9](#k3-9)).
- Logout deletes the cookie but cannot revoke a copied token until expiry ([D16](#d16), [K3.6](#k3-6)). Session restoration, employee request creation and manager reads and decisions check whether the account still has the expected role. The check does not lock the manager row, so a role change outside the application can still occur before the transaction commits. Employee reads still trust a validated role claim until expiry ([K3.7](#k3-7)). Cookies are not port-isolated ([K3.8](#k3-8)).
- The planned scope excludes statutory eligibility, accrual and carry-over; cross-year requests are rejected. No full legal or WCAG compliance is claimed.
- General manager decision history is implemented; [employee-specific history](#idea-02) is deferred. [Decision emails](#fr-13) are local, shared and best-effort, not guaranteed external delivery.
- **A lost decision response.** If the connection drops just after a manager approves a request, it may disappear from the queue. The queue alone cannot tell the manager whether it was approved, rejected or cancelled. I would not treat an empty queue as proof of approval. A draft rejection reason is held in memory and is lost on reload, session loss or a version change. Editing is not implemented.

### Submission readiness

Apply the following checklist before submission ([D35](#d35)). Unchecked items are not claims of completed work. If a mandatory item cannot be completed, disclose it in this section rather than recording a false pass.

- [x] Employee submission and the saved outcome after a later sign-in work end to end.
- [x] Manager approval and rejection both work, with the required decision metadata and rejection reason.
- [x] Authentication, role and ownership restrictions are verified directly against the API.
- [x] Data survives normal container restarts; Docker setup is verified from a clean clone.
- [ ] Mandatory manual QA and final regression have been executed and documented across UI, API and database. The [agent regression](#qa20-final) and [candidate checks](#candidate-performed-manual-qa) are recorded. Remaining candidate manual sign-off is separate.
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

I set a flexible budget of 24 hours to divide the work across the seven calendar days available ([D36](#d36)). I prioritised the core workflow and mandatory QA over optional features. The figures below are estimates, not hours worked or a time limit imposed by the assessment.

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

**22 December, Mauritius.** The agent began [#20](https://github.com/aspyring/leave/issues/20) execution at 10:21. The first timed workload ran from 10:31:30 to 10:41:30 and the post-fix assessment from 10:49:19 to 10:59:19, alongside other work. The natural expiry observation ended at 11:25. Through cleanup and evidence review at 11:26, elapsed time was approximately 65 minutes, including concurrent checks and waiting. This is elapsed agent activity, not candidate hours.

The agent began the implementation baseline at 00:26 Mauritius time on 22 December, after the design review. Work included theme integration, employee and manager changes, browser checks, defect retests and evidence. The first implementation session ran until about 00:56. The agent resumed evidence and documentation work at 04:52 after an interruption. The gap is not recorded as work. This is an agent activity record, not a candidate time entry. No candidate clock log was supplied for [#19](https://github.com/aspyring/leave/issues/19).

At 05:07 Mauritius time the agent began the [colour follow-up](#colour-and-calendar-follow-up). No candidate time was inferred from this session.

On 22 December the agent also completed the [frontend coverage audit](#final-frontend-coverage-audit), including targeted failure checks, a dialog fix and a final regression. This is not candidate manual QA.

The candidate clock log in [docs/evidence/log.csv](./docs/evidence/log.csv) contains seven entries across 17–21 December 2026. The `Duration (minutes)` values total 1,404.5 minutes, or 23 hours 24.5 minutes. The `Duration (HH:MM:SS)` values instead total 23:24:34, a four-second discrepancy in the source log; the phase allocation below uses the minutes column consistently. The descriptions cover planning, journey documentation, design, initial setup, authentication, request endpoints, frontend work, persistence testing, public-holiday and half-day work, source documentation and notification/history implementation.

The CSV records session totals, not time against individual activities. I allocated mixed sessions across phases using their descriptions and marked those splits as estimates; only the overall logged total is directly recorded. The following crosswalk makes the estimates reviewable. Amounts are minutes, using the CSV's recorded `Duration (minutes)` values.

| Log entry (2026) | Logged minutes | Estimated phase allocation (minutes) |
|---|---:|---|
| 17 Dec, 05:27 · Requirements brainstorming and specification | 20.1 | Planning 20.1 |
| 17 Dec, 15:31 · Journey, requirements and initial diagrams | 46.4 | Planning 30; design diagrams 16.4 |
| 17 Dec, 22:52 · Plan, diagrams, setup, backend and README | 533 | Planning 45; design diagrams 75; repository/setup 60; backend 293; QA/build checks 30; README 30 |
| 18 Dec, 14:40 · Login, employee and manager flows | 187 | Frontend 187 |
| 18 Dec, 22:39 · Persistence tests and MVP regression | 114 | QA and fixes 114 |
| 21 Dec, 01:34 · Documentation, holidays, half days and UI | 314 | Backend 75; frontend 100; QA and fixes 25; README 114 |
| 21 Dec, 21:32 · Mailpit, notifications, manager history and frontend cleanup | 190 | Backend 120; frontend 70 |

This judgement-based split does not establish exact time spent on a specific feature, issue or activity. In particular, mixed entries cannot support an exact issue-level effort figure.

The [decision email work](#decision-email-verification) included SMTP integration, failure isolation, browser checks and the [resolver retest](#b15). The 21 December 21:32 entry described starting Mailpit and implementing this notification work. Its estimated backend/frontend time is included below, but the log does not isolate a #26 subtotal.

The [#47](https://github.com/aspyring/leave/issues/47) work covered the shared read, dashboard, regression checks and [history verification](#manager-history-verification). The 21 December 21:32 entry mentions manager history and its estimated backend/frontend allocation includes this work; the log does not give a separate issue duration.

| Phase | Estimated hours |
|---|---|
| Planning and journey map | 1.59 |
| Design diagrams | 1.52 |
| Repository, Docker and database setup | 1.00 |
| Backend (authentication, rules and endpoints) | 8.13 |
| Frontend | 5.95 |
| QA and fixes | 2.82 |
| README and handover | 2.40 |
| **Total from clock log** | **23.41** |

The [#43](https://github.com/aspyring/leave/issues/43) work included public-holiday changes described in the 21 December 01:34 entry. Its 75-minute backend and 100-minute frontend allocations above are estimates across the described holiday, half-day and UI work, not an exact #43-only duration. Agent implementation and verification time is not included in the candidate clock log.

### AI tools used

I used ChatGPT Astra to help organise the requirements and compare options. Codex helped implement the application, write tests, run checks and edit this report. I’ve separated [my manual checks](#candidate-performed-manual-qa) from the [agent’s regression](#mandatory-mvp-regression) so that it is clear who verified what.

The table records each contribution at the time it was made. A pending review refers to that stage. Agent activity is not counted as my own time. MCP stands for Model Context Protocol, the connection the agent used to consult tools and documentation.

| Tool | Contribution | Verification and outstanding review at the time |
|---|---|---|
| Codex ([#20](https://github.com/aspyring/leave/issues/20)) | Ran the [regression](#qa20-final), corrected [B28](#b28), prepared the isolated load fixture and consolidated evidence. | Repeated the full suites, browser journey, SQL reconciliation, recovery and [timed workload](#q20-performance). Candidate review and [handover](#q20-handover) remain separate. |
| ChatGPT | Requirements consolidation, planning alternatives, decision log and documentation updates. | Candidate confirmed [D12](#d12)–[D36](#d36); internal Markdown links and table structure checked during consolidation. At that stage, candidate review of the final files and all application verification were still pending. |
| Codex + Microsoft Learn MCP | Drafted and implemented [#8](https://github.com/aspyring/leave/issues/8) with candidate-approved refinements; verified ASP.NET Core 10 cookie, JWT, CORS, authorisation and test-host APIs against official docs. | Reviewed diffs, ran locked builds, real PostgreSQL tests, Compose/API checks and direct browser verification. Candidate review and full leave workflow QA remain pending. |
| Codex + Microsoft Learn MCP ([#9](https://github.com/aspyring/leave/issues/9)) | Planned and implemented the employee API, PostgreSQL integration tests and QA documentation. Context7 was unavailable; official PostgreSQL/Npgsql documentation supplied provider guidance. | Reviewed the scoped diff, ran baseline and final tests, verified isolated Compose behaviour and persistence, and recorded the [observed evidence](#issue-9-employee-request-verification). Candidate review remains pending; no new clock-in/out total supplied. |
| Codex + Microsoft Learn MCP ([#10](https://github.com/aspyring/leave/issues/10)) | Implemented the approved manager API plan, integration tests, logging fix and documentation. Consulted official EF Core and PostgreSQL guidance; Context7 unavailable. | Locked builds, coordinated PostgreSQL tests and isolated Compose checks in [#10 evidence](#issue-10-manager-endpoint-verification). Candidate review pending. No time-log estimate inferred. |
| Codex + Context7 and shadcn MCP ([#12](https://github.com/aspyring/leave/issues/12)) | Implemented direct browser authentication, Context, login and role homes. Consulted current framework docs and installed Next.js guides. | Reviewed diffs, ran frontend checks, API regression and isolated browser checks; see [#12 evidence](#issue-12-frontend-authentication-verification). Candidate review pending. |
| Codex + Context7 MCP ([#13](https://github.com/aspyring/leave/issues/13)) | Implemented employee UI, API integration, browser probes, fixes and documentation. Consulted React and Next.js docs. | [#13 evidence](#issue-13-employee-frontend-verification); candidate review pending. Human effort not measured; no estimate counted as actual time. |
| Codex + Context7 MCP ([#14](https://github.com/aspyring/leave/issues/14)) | Implemented the manager client, shared details, queue, shadcn confirmations and recovery. Used GitHub CLI for scope and Next.js DevTools for diagnostics. | [Automated browser, database and regression evidence](#issue-14-manager-frontend-verification). Candidate review and manual QA pending. No clock-in/out data supplied; no human effort inferred. |
| Codex + Context7 MCP ([#15](https://github.com/aspyring/leave/issues/15)) | Read the issue with GitHub CLI, checked EF Core, React and Base UI docs, implemented cancellation, tests and documentation. | Diff review, [Release regression, Playwright, direct HTTP and PostgreSQL checks](#issue-15-cancellation-verification). No human clock-in/out data supplied; candidate review pending. |
| Codex ([#16](https://github.com/aspyring/leave/issues/16)) | Inspected GitHub scope, design and existing tests; added manager confirmation details and updated documentation. | [Regression, Playwright, API and SQL evidence](#issue-16-decision-metadata-verification). Context7 unavailable; reused existing interfaces. Human time not supplied; candidate review pending. |
| Codex (mandatory regression) | Audited main, GitHub issues and project, ran clean Compose, automated tests, browser, direct HTTP and SQL checks; updated this report. | [Agent evidence and limits](#mandatory-mvp-regression); candidate review and actual time pending. |
| Codex ([#18](https://github.com/aspyring/leave/issues/18)) | Implemented date assessment, tests, preview and saved confirmation; ran isolated browser, API and SQL checks. | [Evidence](#issue-18-working-day-consistency). Context7 unavailable. Human effort not supplied; candidate review pending. |
| Codex (documentation review) | Edited the report, linked project records and helped express the reasoning behind my recorded decisions in the first person. | Documentation checks only. This edit adds no application test results or candidate hours. |
| Codex ([#17](https://github.com/aspyring/leave/issues/17)) | Checked the Ministry consolidation, implemented the migration, reconciliation, request changes and employee interface, and prepared the read-only upgrade report. | The agent ran the [balance checks](#leave-balance-verification). Candidate approval of the plan is not a candidate test or a review of the final code. |
| Codex ([#43](https://github.com/aspyring/leave/issues/43)) | Researched the government notices, implemented the calendar and preview, and updated tests and this report. Context7 was unavailable; the agent consulted official EF Core and React documentation. | The candidate independently checked the two calendars and additional-day communiqué and approved the decisions. The [verification](#public-holiday-verification) was agent-executed; candidate code review remains separate. |
| Codex ([#39](https://github.com/aspyring/leave/issues/39)) | Implemented the approved period and calendar changes, tested them and recorded [browser and database evidence](#half-day-verification). Used shadcn MCP, the Base Nova registry and published DayPicker declarations because Context7 was unavailable. | Agent checks are not candidate QA or human effort. No candidate hours supplied; review and remote delivery remain outstanding. |
| Codex ([#26](https://github.com/aspyring/leave/issues/26)) | Checked official Mailpit and package sources when Context7 was unavailable, implemented the approved design, tested SMTP and recorded [agent evidence](#decision-email-verification). | Candidate review and actual hours remain separate. |
| Codex ([#47](https://github.com/aspyring/leave/issues/47)) | Implemented the approved read and dashboard, extended integration tests and ran isolated [browser and persistence checks](#manager-history-verification). Context7 was unavailable; existing project patterns were used. | Candidate review remains separate. |
| Codex ([#19](https://github.com/aspyring/leave/issues/19)) | Audited the merged screens, rendered design alternatives and implemented the approved changes. Context7 was unavailable; checked official shadcn and next-themes guidance, package metadata and installed source. | [Browser, database and build evidence](#frontend-accessibility-verification) is agent-executed. Candidate review is outstanding. |
| Codex ([#19](https://github.com/aspyring/leave/issues/19) follow-up) | Applied the candidate's palette feedback, inspected the earlier picker and tested resolved CSS in Chromium. | [Contrast, screenshots and regression results](#colour-and-calendar-follow-up). Candidate review remains separate. |
| Codex ([#19](https://github.com/aspyring/leave/issues/19) verification) | Compared existing browser evidence with delivered controls, reproduced and fixed [B27](#b27), and retained mutation and recovery checks. | [Final matrix and limitations](#final-frontend-coverage-audit). The candidate accepted the appearance, not the agent's QA as personal testing. |

---

## 13. System design

I reviewed and confirmed four diagrams: use case, entity relationship (ER), class and data flow. They describe the design I approved, including optional features. The diagrams alone do not show which parts have been implemented.

I removed the state diagram in [#4](https://github.com/aspyring/leave/issues/4#event-39762720395); the [business rules](#34-proposed-rules), lifecycle constraints and their QA checks remain unchanged. I confirmed the ER, class and data flow design choices in [D37](#d37)–[D49](#d49).

### 13.1 Use case diagram

The diagram describes externally visible user goals and the system boundary, not the order of screens or internal processing. Three actors appear outside the boundary: Guest (unauthenticated user), authenticated Employee and authenticated Manager. Guest represents an authentication state, not a stored user role. Solid lines denote associations, not workflow transitions. Unmarked use cases are Must-have; dashed outlines and explicit priority labels identify optional capabilities. The model uses Mermaid as a GitHub-friendly approximation of a Unified Modeling Language (UML) use case diagram.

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
            Email([Decision email to owner - local capture])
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
    UC09 -. after commit .-> Email
    UC10 -. after commit .-> Email
    class Email optional;
```

#### Use case traceability

| ID | Actor | Goal and successful outcome | Priority | Requirements | Representative QA |
|---|---|---|---|---|---|
| <a name="uc-01"></a>UC-01 | Guest (unauthenticated user) | Sign in with valid credentials and access the appropriate role-specific dashboard. | Must | [FR-01](#fr-01), [NFR-04](#nfr-04) | [QA6](#qa6), [QA10](#qa10), [QA34](#qa34) |
| <a name="uc-02"></a>UC-02 | Employee and Manager | Sign out, clear the browser session and return to sign-in. | Must | [NFR-04](#nfr-04), [D16](#d16) | [QA34](#qa34) |
| <a name="uc-03"></a>UC-03 | Employee | Submit a valid leave request; the API saves it as Pending and returns the calculated duration. | Must | [FR-02](#fr-02), [FR-07](#fr-07) | [QA1](#qa1), [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37) |
| <a name="uc-04"></a>UC-04 | Employee | View only their own requests, saved outcomes and rejection reasons, including after a later sign-in. | Must | [FR-03](#fr-03), [FR-05](#fr-05) | [QA2](#qa2), [QA3](#qa3), [QA5](#qa5), [QA14](#qa14) |
| <a name="uc-05"></a>UC-05 | Employee | Confirm cancellation of their own pending request; retain the cancelled record and restore reserved days. | Must | [FR-06](#fr-06), [FR-08](#fr-08) (conditional) | [QA15](#qa15), [QA19](#qa19) (conditional) |
| <a name="uc-06"></a>UC-06 | Employee | View their remaining annual and sick leave balances for the selected supported calendar year. | Should | [FR-08](#fr-08) | [QA19](#qa19), [QA38](#qa38) |
| <a name="uc-07"></a>UC-07 | Employee | Edit their own pending request; revalidate and persist changes, adjusting any existing reservation. | Could | [FR-11](#fr-11), [FR-07](#fr-07) | [QA23](#qa23), [QA24](#qa24) |
| <a name="uc-08"></a>UC-08 | Manager | View pending requests from any employee and inspect a request's details before deciding. | Must | [FR-04](#fr-04), [NFR-04](#nfr-04) | [QA4](#qa4), [QA12](#qa12) |
| <a name="uc-09"></a>UC-09 | Manager | Confirm approval of a reviewed pending request; persist the Approved outcome, deciding manager and timestamp. | Must | [FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05) | [QA2](#qa2), [QA8](#qa8), [QA14](#qa14), [QA29](#qa29) |
| <a name="uc-10"></a>UC-10 | Manager | Enter a non-blank rejection reason and confirm rejection; persist the Rejected outcome, reason, deciding manager and timestamp. | Must | [FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05) | [QA3](#qa3), [QA13](#qa13), [QA14](#qa14), [QA29](#qa29) |
| <a name="uc-11"></a>UC-11 | Manager | View the shared history of approved and rejected requests. | Should | [FR-10](#fr-10) | [QA12](#qa12) |

#### Preconditions and cross-cutting behaviour

- [UC-01](#uc-01) (sign in) is accessible without an authenticated session. Guests can open the login page and submit credentials; valid credentials establish a session and determine the dashboard from the stored Employee or Manager role. Invalid credentials leave the user unauthenticated. No Guest role is stored in the database. [UC-02](#uc-02) (sign out) is available to authenticated employees and managers; signing out or session expiry returns the browser to the unauthenticated state. See [FR-01](#fr-01), [QA6](#qa6), [QA10](#qa10) and [QA34](#qa34).
- All protected use cases require a valid authenticated session; the API enforces role and ownership independently of the UI ([NFR-04](#nfr-04)). Guests cannot access protected pages or API resources. A valid session is a precondition, not an action repeated inside every use case. Managers cannot submit leave or edit/cancel an employee's request; employees cannot review the manager queue, decide requests or view another employee's records.
- Submission and editing apply the date, overlap and working-day rules in [FR-07](#fr-07). [FR-09](#fr-09) (public holiday exclusion; Should) is part of the automatic day calculation, and [FR-12](#fr-12) (half days; Could) is a request-form option, not an independent user goal. Editing remains conditional on [FR-11](#fr-11). Balance validation, reservation and restoration are internal behaviour of the relevant use cases under [FR-08](#fr-08).
- Approval and rejection are distinct user goals. Rejection reason and decision metadata are mandatory parts of the corresponding successful decision, not standalone use cases. Decisions, cancellation and edits are permitted only while Pending; request versions, transactions and employee-level locks protect state and integrity ([NFR-05](#nfr-05)). A stale decision requires a fresh review. Terminal outcomes remain final.
- The UI provides confirmation dialogs for terminal actions, inline validation, loading/empty states and persistent errors as specified in [NFR-06](#nfr-06). A failed action does not imply a saved change.
- [IDEA-01](#idea-01) was added as [FR-13](#fr-13) on 21 December. The dashed links show optional post-commit capture, not a prerequisite for [UC-09](#uc-09) or [UC-10](#uc-10). [Employee-specific history](#idea-02) remains outside this diagram.

Keep this model consistent with the [requirements](#39-requirements), [journey](#6-the-journey) and [QA record](#9-qa-record). The use case model was reviewed before ER design; see the QA record for executed checks. Update the model if optional scope is deferred or the shipped implementation differs.

### 13.2 Entity relationship diagram

The email change adds no application entity. The existing request, owner and deciding manager supply the content. Mailpit's separate capture file is not an application delivery ledger ([D58](#d58)).

**Relational model - candidate-approved design choices.** The [balance migration](./backend/Data/Migrations/20261219004915_AddLeaveBalances.cs) now implements the balance table. The [holiday migration](./backend/Data/Migrations/20261220231420_AddPublicHolidays.cs) implements the shared calendar. See the [use cases](#131-use-case-diagram), [business rules](#34-proposed-rules) and [requirements](#39-requirements).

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

The diagram shows physical foreign keys only. The holiday calendar is checked in one read and filtered by year and date range, so it has no foreign key to a request. A request's corresponding balance is found by employee, leave type and the year of its start date; there is no separate balance identifier on the request. The [balance service](./backend/Leave/LeaveBalanceService.cs) validates the matching allocation under the employee lock and updates it in the request transaction ([FR-08](#fr-08)). Solid identifying relationships form part of the balance's composite primary key; dashed relationships are non-identifying. The two relationships between users and requests have distinct meanings.

#### Entity responsibilities and keys

| Entity | Responsibility and proposed keys | Scope | Requirements |
|---|---|---|---|
| `users` | One account per person; generated bigint primary key; canonical email uniquely identifies sign-in; display name, password hash and one role (`Employee` or `Manager`). Guest is not persisted. | Must | [FR-01](#fr-01), [NFR-04](#nfr-04) |
| `leave_types` | Seeded reference data: stable codes `Annual` and `Sick`, with readable names. No administrative leave-type management. | Must | [FR-02](#fr-02), [FR-08](#fr-08) (conditional balance) |
| `leave_requests` | One row per request, including owner, type, date range, calculated duration, status, final decision metadata, timestamps and version. Retain terminal rows. | Must; half-day behaviour is Could | [FR-02](#fr-02), [FR-03](#fr-03), [FR-04](#fr-04), [FR-05](#fr-05), [FR-06](#fr-06), [FR-07](#fr-07), [FR-10](#fr-10), [FR-11](#fr-11), [FR-12](#fr-12), [NFR-05](#nfr-05) |
| `leave_balances` | Composite primary key `(employee_id, leave_type_code, calendar_year)`; initial allocation and available balance stored as exact decimals. | Should ([FR-08](#fr-08)) | [FR-08](#fr-08), [D20](#d20) |
| `public_holidays` | One row per official holiday date, with its name; dates for 2026 and 2027, [checked against the notices](#mauritius-public-holidays). | Should ([FR-09](#fr-09)) | [FR-09](#fr-09), [D18](#d18) |

All fields shown are required except the three decision-related fields explicitly marked nullable. `decimal` denotes PostgreSQL `numeric(5,1)` / C# `decimal`, not floating-point arithmetic. `date` maps to C# `DateOnly`; `timestamptz` stores UTC instants.

Generated bigint IDs, email sign-in, the separate leave-type lookup, final decision fields on the request, and stored allocation/remaining values are confirmed design choices (see [D37](#d37)–[D40](#d40)). The [EF Core mapping](./backend/Data/AppDbContext.cs) uses the approved composite key. See the [PostgreSQL checks](#leave-balance-verification).

Normalise email consistently before storage and lookup (for the proposed dummy accounts, trim and use invariant lowercase); never expose password hashes through API DTOs. No plaintext credentials, JWTs or Guest records are stored.

#### Relationships and cardinalities

| Relationship | Cardinality and meaning |
|---|---|
| User submits request | Each request has exactly one employee owner; an employee can have zero or many requests. |
| User decides request | Each request has zero or one deciding manager; a manager can decide zero or many requests. Pending and Cancelled rows have no deciding manager. |
| Leave type classifies request | Each request has exactly one type; a type can classify zero or many requests. |
| User owns balance | Each balance has exactly one employee owner; an employee can have zero or many balance rows across types and years. |
| Leave type classifies balance | Each balance has exactly one type; a type can classify zero or many balance rows. |

A foreign key confirms that the referenced user exists. It cannot tell whether that user is an employee or a manager, so the backend checks the role. There is no manager-to-employee assignment: managers share the queue. Restrict deletion of referenced users and types; no user, type or request deletion workflow is in scope.

#### Integrity constraints and indexes

| Area | Proposed enforcement | Representative QA |
|---|---|---|
| Accounts and references | Primary keys, unique canonical email, required fields, role check; foreign keys from requests and balances to users/types, with restrictive deletion; API enforces roles and ownership. | [QA4](#qa4), [QA5](#qa5), [QA10](#qa10), [QA11](#qa11), [QA27](#qa27), [QA28](#qa28) |
| Request dates and duration | Database checks: end date is not before start date, dates share a year, duration is positive and in 0.5-day increments; `day_part` in `FullDay`, `Morning`, `Afternoon`. A half day has identical dates and duration 0.5; full-day duration is a whole number. API computes working days, rejects past start and zero working days, and validates holiday coverage. Both halves require one working date. | [QA7](#qa7), [QA16](#qa16), [QA18](#qa18), [QA21](#qa21), [QA22](#qa22), [QA25](#qa25), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| Decision consistency | Status check permits `Pending`, `Approved`, `Rejected`, `Cancelled`. Approved/Rejected require both decision fields; Pending/Cancelled require both to be null. Only Rejected has a non-blank rejection reason; other statuses have null reason. API enforces allowed transitions, manager role and immutable terminal outcomes. | [QA2](#qa2), [QA3](#qa3), [QA8](#qa8), [QA13](#qa13), [QA14](#qa14), [QA15](#qa15), [QA29](#qa29) |
| Balance integrity | Composite primary key prevents duplicate employee/type/year allocations. Check allocated and remaining values are non-negative half-day increments and remaining does not exceed allocated. Supported years are 2026/2027; seed only employees. API coordinates reservation and restoration. | [QA19](#qa19), [QA20](#qa20), [QA27](#qa27), [QA38](#qa38) |
| Concurrency and active overlaps | Version starts at 1 and remains positive; increment after successful mutations. Service obtains the employee row lock before querying authoritative state, checking overlaps and modifying records in one transaction. Stale manager versions return 409. | [QA17](#qa17), [QA20](#qa20), [QA24](#qa24), [QA25](#qa25), [QA29](#qa29), [QA39](#qa39) |
| Read paths | Propose indexes on requests `(employee_id, status, start_date, end_date)` for overlap queries, `(employee_id, created_at)` for own history, `(status, created_at)` for manager queue and `(status, decided_at)` for decided history if delivered. Index deciding-manager FK if useful. Primary/unique keys already index balances, holiday dates, type codes and email. Review query plans before adding further indexes. | [QA12](#qa12), [QA43](#qa43) (conditional performance) |

Enforce the database checks through migrations and test the constraints against actual PostgreSQL; use the existing linked QA scenarios and the planned integration suite, not an in-memory substitute. The API remains responsible for cross-row and time-dependent rules. Static checks cannot alone prove a valid state transition, an overlap-free request, or correct available balance.

#### Balance and decision persistence

**Implemented balances.** With [FR-08](#fr-08) enabled, reserve the calculated duration at creation, leave the reservation unchanged on approval, and restore it exactly once on rejection or cancellation.

If [editing](#fr-11) is implemented, a pending edit must release the previous reservation and apply the new reservation (including a different type or year) atomically, after validation; a failed edit rolls back everything. The original request is excluded from its own overlap check. No reservation ledger is needed for the agreed scope.

The calculation must always satisfy `remaining_days = allocated_days - sum(days_taken of matching Pending or Approved requests)` for each employee, leave type and requested year. Use `start_date`, not the submission timestamp, because a December submission can reserve leave in January. Rejected and Cancelled requests remain in history but do not consume days.

The [initialiser](./backend/Leave/LeaveBalanceInitialiser.cs) locks the employee record, which exists even when the balance does not. It calculates usage from saved durations and inserts only missing rows. For example, eight days already used leave 14 of 22 Annual days. A restart compares 14 with 22 minus eight, rather than subtracting eight again from 14. The [read-only report](./docs/balance-preflight.sql) identifies conflicting records before an upgrade.

If a supported row is missing during a write, the same calculation runs before changing the request. A Pending request is therefore still counted when the service reconstructs a balance for cancellation. Restoring its original duration then releases it exactly once. Database constraints prevent out-of-range totals; the service checks the relationship with requests. A mismatch fails the operation instead of rewriting the balance.

**Overlap** ([D41](#d41)): compare inclusive calendar ranges for the same employee, across all types, in Pending or Approved status; two single-day half requests on the same date conflict only when their half-day periods match, and a full day conflicts with either half. Even intersecting ranges that share only a non-working day conflict; working-day exclusions affect the duration, not the date-range conflict rule. A working-time-only overlap policy was considered but not selected.

**Decisions.** Store the final manager, timestamp and rejection reason (if applicable) directly on the request. There is at most one decision; general decision history reads Approved/Rejected rows. Keep Cancelled rows for the employee's own history. `updated_at` records the latest mutation, not a separate cancellation audit trail. No separate decisions, audit events, session, role or team tables are necessary for the current fixed-role, JWT-based scope. Full edit history and per-employee manager history are not being introduced.

The balance service restores the saved duration, not a new calculation. Holiday exclusions never reprice old reservations ([D54](#d54)). The existing decimal columns also hold half-day charges and balances without a migration.

**Approval and implementation boundary:** the candidate confirmed generated bigint IDs, email login, a separate leave-type reference table, decision metadata on the request, stored allocated and remaining days, and inclusive calendar-range overlap checks. The original design review did not execute migrations. The [later checks](#leave-balance-verification) cover the mapping and migration in PostgreSQL.

### 13.3 Class diagram

**Logical class model - candidate-approved boundaries ([D42](#d42)–[D45](#d45)).** This is a design view of the ASP.NET Core backend, not an inventory of implemented classes. It follows [D26](#d26), the approved [ER model](#132-entity-relationship-diagram), and the [use case traceability](#use-case-traceability). Controller/service boundaries are confirmed; exact class and operation names, signatures and endpoints remain implementation details. No additional tables or functional requirements are introduced.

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
        +GetPublicHolidays()
    }
    class ManagerLeaveController {
        +ListPending()
        +GetRequest()
        +Approve()
        +Reject()
        +ListHistory()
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
        +ReadHolidaysAsync()
        +ListOwnAsync()
        +GetOwnAsync()
        +CancelAsync()
        +EditAsync()
        +ListPendingAsync()
        +GetForManagerAsync()
        +DecideAsync()
        +ListHistoryAsync()
    }
    class LeaveCalculator {
        +CountWorkingDays(start, end, holidays)
        +Duration(start, end, part, holidays)
        +Intersects(start, end, part)
    }
    class LeaveBalanceService {
        +GetOwnBalancesAsync()
        +ReserveAsync()
        +ApplyOutcomeAsync()
        +LoadAsync()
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
    ManagerLeaveController ..> LeaveDecisionNotificationService : after commit
    LeaveDecisionNotificationService ..> AppDbContext : read saved decision
    LeaveDecisionNotificationService ..> LeaveDecisionEmailTemplate
    LeaveDecisionNotificationService ..> IEmailSender
    IEmailSender <|.. SmtpEmailSender
    LeaveRequestService ..> LeaveCalculator
    LeaveRequestService ..> LeaveBalanceService
    LeaveRequestService ..> TimeProvider
    LeaveRequestService ..> AppDbContext
    LeaveBalanceService ..> AppDbContext
```

`LeaveBalanceService` and its controller operation implement [FR-08](#fr-08). `EditRequest`/`EditAsync` are conditional on [FR-11](#fr-11). `ListHistory`/`ListHistoryAsync` implement [FR-10](#fr-10). The calendar read and submission share [FR-09](#fr-09) validation. The same calculation supplies the working-date check for [FR-12](#fr-12). Dependencies are shown with dashed arrows; they are not ownership or inheritance relationships. `PasswordHasher<User>` and `TimeProvider` are framework types, not custom implementations. The authentication controller's sign-out operation represents the session boundary; ASP.NET Core clears the matching cookie directly as confirmed in [D47](#d47). No JWT revocation or server-side session table is implied.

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
        +LeaveDayPart DayPart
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

This entity view maps one-to-one to the ER model; the two User associations have different meanings and require backend role checks. `RejectionReason` is nullable except on rejection. `DateTime` timestamps are UTC; `DateOnly` avoids leave-date time zone shifts. `UserRole`, `LeaveDayPart` and `LeaveStatus` are C# enums mapped to the approved database string values (not additional tables). Leave type remains a separate reference entity, not an enum-only schema. Both `LeaveBalance` and `PublicHoliday` are implemented; the holiday calendar has no direct foreign key to requests.

#### Class responsibilities and verification

| Class or component | Responsibility | Representative QA |
|---|---|---|
| `AuthController`, `AuthService`, `JwtTokenService` | Public sign-in, credential verification using ASP.NET Core PasswordHasher, JWT issuance with one-hour lifetime, current-user identity; protected sign-out at the session boundary. See the confirmed cookie transport and CSRF design in [13.4](#134-data-flow-diagram). | [QA6](#qa6), [QA10](#qa10), [QA34](#qa34), [QA35](#qa35) |
| `EmployeeLeaveController` | Employee-only HTTP actions; obtain identity from authenticated claims, map input/output DTOs and return appropriate status codes. Never trust an employee ID supplied by a client as proof of ownership. | [QA1](#qa1), [QA5](#qa5), [QA11](#qa11), [QA15](#qa15), [QA23](#qa23) |
| `ManagerLeaveController` | Manager-only queue, detail and decision actions; read-only decision history. Forward reviewed version and reason to the service. | [QA2](#qa2), [QA3](#qa3), [QA4](#qa4), [QA12](#qa12), [QA13](#qa13), [QA29](#qa29) |
| `LeaveRequestService` | Shared business rules, role/ownership scoping, terminal state checks, request creation, cancellation, decisions and reads (editing was descoped under [D63](#d63)); own transaction and employee-level row lock for every mutation. | [QA8](#qa8), [QA14](#qa14), [QA17](#qa17), [QA24](#qa24), [QA39](#qa39), [QA42](#qa42) |
| `LeaveCalculator` | Pure calculation of working-day duration and inclusive date overlap. The service supplies checked holiday dates for [FR-09](#fr-09); the period determines the charge and whether intersecting dates conflict. No database or HTTP dependency. | [QA16](#qa16), [QA18](#qa18), [QA21](#qa21), [QA25](#qa25), [QA36](#qa36), [QA37](#qa37) |
| `LeaveBalanceService` | Read yearly allocations; validate, reserve or restore tracked balance rows within the request service's existing transaction. No independent commit. | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38) |
| `AppDbContext` | EF Core entity mappings, queries, persistence and database constraints. Optional DbSets only for delivered features. | [QA9](#qa9), [QA27](#qa27), [QA42](#qa42) |
| `TimeProvider` and business-date conversion | Inject time for deterministic testing; compute the Mauritius business date and UTC timestamps. | [QA16](#qa16), [QA40](#qa40) |
| ASP.NET Core authorisation, JWT middleware, exception handling and `ILogger` | Cross-cutting role policies, token validation, ProblemDetails, safe correlation and structured logging. No separate class or library required merely to wrap built-in functionality. | [QA4](#qa4), [QA6](#qa6), [QA35](#qa35), [QA45](#qa45) |

#### Proposed DTO boundaries

DTOs are separate from EF entities. The following are illustrative contracts, not final API signatures. Never serialise `User.PasswordHash`, navigation graphs or internal token material in ordinary responses.

| DTO | Proposed fields and purpose |
|---|---|
| `SignInRequest` | Email and password; validate on server, never log credentials. |
| `CurrentUserResponse` | Id, display name, email, role; no password hash or JWT. JWT issuance remains inside ASP.NET Core; the JWT is sent only in the HttpOnly cookie, not in the JSON DTO. |
| `CreateLeaveRequest` / `EditLeaveRequest` | Leave type code, start date, end date and optional day part on creation. Editing is not implemented. Owner, calculated duration, state and timestamps are server-controlled. |
| `ApproveLeaveRequest` / `RejectLeaveRequest` | Reviewed version; rejection additionally requires non-blank reason. Manager identity and decision timestamp are server-controlled. |
| `CancelLeaveRequest` | Reviewed version only. Employee identity, status and UTC timestamp are server-controlled. |
| `LeaveRequestResponse` | Request id, type, dates, day part, duration, status, timestamps, final decision metadata and version. Manager-facing response may include employee identity; employee responses are restricted to owned requests. |
| `LeaveBalanceResponse` | Leave type, calendar year, allocated days and remaining days for the authenticated employee. |

#### Transaction and dependency boundaries

- Controllers handle HTTP and authorisation policies; services enforce ownership, business rules and atomic transitions. Keep `AppDbContext` scoped per request and use the same instance/transaction across request and balance changes. Do not create a generic repository layer just to wrap EF Core.
- For any leave mutation, identify the target employee from authenticated identity or an authorised request lookup, acquire that employee's row lock inside the transaction, then re-read authoritative request/balance state before checking transitions, versions, overlap and availability. Never rely on a pre-lock snapshot. A failed mutation rolls back all changes. Increment version on each successful mutation; manager decisions require the reviewed version and stale decisions return 409.
- Calendar overlap uses the approved inclusive-range interpretation ([D41](#d41)), not the set of counted working days. Only active Pending/Approved requests block overlap; opposite single-day halves remain compatible. Day-count calculation is independent of overlap detection.
- Confirmed service separation ([D42](#d42)–[D45](#d45)): keep a single request service for both roles and a small pure calculator; use the shared scoped balance helper for availability and reservations. The balance helper never owns a second transaction.
- Authenticated identity comes from validated JWT claims; Next.js remains a presentation-only frontend; the browser calls ASP.NET Core directly. See the approved cookie and CSRF flow in [13.4](#134-data-flow-diagram). Authentication middleware, exception handling and logging remain cross-cutting rather than business entities.

**Implementation boundary:** the [balance service](./backend/Leave/LeaveBalanceService.cs) is implemented. The MVP uses separate controllers, one shared request service, a calculator with no database dependencies and direct EF Core access. The helper stages changes on the same scoped context. Only the request service saves and commits a request mutation. The [startup initialiser](./backend/Leave/LeaveBalanceInitialiser.cs) owns its separate per-employee transactions. The authentication classes and DTOs are delivered as described in the [API setup](#authentication-api) and [issue #8 verification](#issue-8-authentication-verification). The shared service now handles [employee create/list/detail/cancel](#employee-requests-api) and [manager pending review and decisions](#manager-requests-api). The same service reads [shared decisions](#fr-10). Editing is historical design only ([D63](#d63)).

### 13.4 Data flow diagram

**Approved logical data flow - candidate confirmed [D46](#d46)–[D49](#d49).** The diagrams describe movement of data, not a state diagram or an API route inventory. They follow the [use case model](#131-use-case-diagram), [ER model](#132-entity-relationship-diagram) and approved [class model](#133-class-diagram). Existing requirements and feature priorities remain unchanged. The transport/security choices below refine [D11](#d11), [D15](#d15)–[D17](#d17) and are confirmed in [D46](#d46)–[D49](#d49).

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
    P -->|Own requests, outcomes and yearly balances| E
    M -->|Queue queries and reviewed decisions| P
    P -->|Request details and decision results| M
    P -. Decision email after commit .-> MP[Local Mailpit inbox]
    E -->|Sign-out request| P
    M -->|Sign-out request| P
    P -->|Session cleared| E
    P -->|Session cleared| M
```

PostgreSQL and Next.js are inside the system boundary at this level. Guest is an unauthenticated actor, not a stored role.

<a name="level-1--logical-data-flows"></a>

#### Level 1 - logical data flows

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
        D4[(D4 Yearly balances)]
        D5[(D5 Public holidays)]
        P1 -->|Credentials or HttpOnly cookie; required CSRF header for unsafe methods| P2
        P2 -->|Safe identity result; Set-Cookie or deletion| P1
        P2 -->|Account lookup| D1
        D1 -->|Account and password hash| P2
        P1 -->|HttpOnly cookie and request with period or query including calendar year; CSRF header for mutations| P3
        P3 -->|Safe response DTO including holiday previews or ProblemDetails| P1
        P3 -->|Employee lock and account lookup| D1
        D1 -->|Account identity and role| P3
        P3 -->|Queries and atomic changes| D2
        D2 -->|Request records and versions| P3
        P3 -->|Type lookup| D3
        D3 -->|Type codes and names| P3
        P3 -->|Balance queries and atomic changes| D4
        D4 -->|Yearly allocations and remaining days| P3
        P3 -->|Calendar query| D5
        D5 -->|Dates and names| P3
    end
    G -->|Credentials| P1
    P1 -->|Login result and cookie| G
    E -->|Own queries, submission, edit or cancellation| P1
    P1 -->|Own data and action results| E
    E -->|Sign-out request| P1
    P1 -->|Session cleared| E
    M -->|Queue queries and decisions with version| P1
    P1 -->|Queue, details and action results| M
    P3 -. Committed reference .-> Notify[Decision email service]
    D1 -->|Owner mailbox and display names| Notify
    D2 -->|Saved revision, decision and original charge| Notify
    Notify -. Internal SMTP .-> MP[Local Mailpit inbox]
    M -->|Sign-out request| P1
    P1 -->|Session cleared| M
```

| Diagram label | Responsibility |
|---|---|
| <a name="dfd-p1"></a>P1 | Browser interface and direct API client |
| <a name="dfd-p2"></a>P2 | Authentication and identity |
| <a name="dfd-p3"></a>P3 | Leave queries and changes |
| <a name="dfd-d1"></a>D1 | Users |
| <a name="dfd-d2"></a>D2 | Leave requests |
| <a name="dfd-d3"></a>D3 | Leave types |
| <a name="dfd-d4"></a>D4 | Yearly balances |
| <a name="dfd-d5"></a>D5 | Public holidays |

The diagram uses local labels: the data stores above are not decisions from [section 4](#4-decision-log). All stores are logical tables within one PostgreSQL database, not separate services. [P3](#dfd-p3) includes the ASP.NET Core authorisation middleware, controllers, shared request service, pure calculator and balance helper. Optional stores and flows apply only if the corresponding features are delivered. The login and logout transport is detailed below; no password hash, JWT response body or internal database record is returned to browser JavaScript.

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

- **Transport:** Next.js serves the UI and client JavaScript. Browser-side `fetch` calls the configured ASP.NET Core API base URL with `credentials: "include"`; no Next.js API forwarding, backend for the frontend (BFF), reverse proxy or frontend database access. ASP.NET Core permits CORS with credentials only for the exact configured frontend origin (scheme, hostname and port). A preflight (OPTIONS) may request the permitted methods and headers without authentication or a CSRF header. Never allow credentials with a wildcard origin. The API validates authentication, roles and ownership on protected calls. CORS is not authorisation.
- **Cookie:** ASP.NET Core issues and validates the JWT, sets a host-only cookie (omit Domain) with HttpOnly, SameSite=Lax, Path=/api and expiry no later than the JWT's one-hour expiry. Use Secure over HTTPS and an explicit local HTTP exception only for the assessment environment. Use the same hostname and scheme for frontend and API; different ports are different origins but do not make them cross-site. Cookies are not isolated by port, so do not treat a port or cookie path as a security boundary.
- **Storage and sign-out:** Keep JWTs out of React state, browser storage, JSON response bodies, URLs or logs. Do not cache authenticated responses (`Cache-Control: no-store`). Logout is a CSRF-protected API POST that clears the cookie with the matching name and path; previously copied JWTs remain valid until expiry. The design uses neither refresh tokens nor a session table.
- **CSRF:** ASP.NET Core requires the exact configured trusted `Origin` and a custom header (`X-CSRF-Protection: 1`) for every unsafe browser request, including login and logout. Reject missing, null or mismatched origins or headers with 403, before any mutation. GET/HEAD do not mutate business data; OPTIONS handles preflight only. SameSite and CORS complement but do not replace the server-side CSRF check.
- **Direct API tools** do not bypass authentication. For manual QA, use a cookie jar and send the configured Origin and required custom header on unsafe requests, including login. Tests can inject invalid or expired cookie JWTs in controlled fixtures without exposing tokens through browser-facing endpoints. No additional bearer-header login endpoint is required.
- **Local networking:** publish both frontend and API on loopback only, for normal browser use and independent API testing. The proposed Compose mappings are `127.0.0.1:3000:3000` and `127.0.0.1:8080:8080`; use `localhost` consistently in the browser. PostgreSQL is reachable only through the Compose network; use `docker compose exec` for inspection. Exact ports, service names and environment variable names are implementation details. Local HTTP is not production security; production requires HTTPS and a reviewed deployment configuration.
- **Restoring a session (bootstrap):** On initial load and refresh, the browser requests the current identity directly from the API with credentials. React Context stores only the safe account details and the loading and authentication state. Do not render protected data until identity is confirmed. A 401 clears UI authentication state and returns the user to login; a 403 shows a forbidden message without treating the user as unauthenticated. ASP.NET Core may clear the matching expired/invalid cookie. The API remains the security boundary.

Implementation reference: [OWASP CSRF prevention guidance](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html). Local authentication transport is implemented; see [#12 evidence](#issue-12-frontend-authentication-verification) for coverage and limitations.

#### Main data flows and verification

[F5](#f5) now covers cancellation and restoration. [F6](#f6) includes the employee's balance lookup. It also covers shared manager history. Editing was descoped ([D63](#d63)).

| Flow | Data and processing | Result / failure behaviour | Traceability |
|---|---|---|---|
| <a name="f1"></a>F1 - Sign in and restore session | The guest sends credentials directly to the API with the required origin and header. AuthService checks the password hash. ASP.NET Core sets the HttpOnly JWT cookie. On reload, the browser uses the cookie to retrieve safe account details. | Successful sign-in opens the correct dashboard. Invalid credentials do not start a session. Expiry requires a new sign-in. | [FR-01](#fr-01), [NFR-04](#nfr-04), [QA10](#qa10), [QA34](#qa34), [QA35](#qa35) |
| <a name="f2"></a>F2 - Employee submission | The browser sends the type, dates and selected day part ([FR-12](#fr-12), [QA25](#qa25)). The API identifies the employee. Within one transaction, the service locks the employee row, validates the current data, checks period conflicts and reserves the holiday-aware charge for the requested year. | The API saves the Pending request and returns its DTO. Invalid input or conflicts leave no partial changes. | [FR-02](#fr-02), [FR-07](#fr-07), [FR-08](#fr-08), [QA1](#qa1), [QA17](#qa17), [QA20](#qa20), [QA39](#qa39) |
| <a name="f3"></a>F3 - Manager review and decision | The manager reviews the Pending request and submits that version with the decision. Rejection requires a reason. The service locks the employee row, checks the state and version again and records the manager and UTC time. Only rejection restores a balance. | The API commits one decision or returns 409 for a stale or final request. After commit the API attempts [local capture](#fr-13). It cannot apply the same decision or balance change twice. | [FR-04](#fr-04), [FR-05](#fr-05), [NFR-05](#nfr-05), [QA2](#qa2), [QA3](#qa3), [QA13](#qa13), [QA14](#qa14), [QA29](#qa29) |
| <a name="f4"></a>F4 - Employee returns later | The employee signs in again if necessary. The API retrieves only that employee’s requests, with saved outcomes and any available balances. | The UI shows saved values without exposing other employees’ records. | [FR-03](#fr-03), [QA5](#qa5), [QA9](#qa9), [QA2](#qa2), [QA3](#qa3) |
| <a name="f5"></a>F5 - Cancel or edit | The owner asks to cancel or, if available, edit a request. The service locks the employee row, checks that the request is Pending and validates any edit. Any balance adjustment or restoration belongs to the same transaction. | The API returns the updated DTO and version or rejects the change without modifying the record. | [FR-06](#fr-06), [FR-11](#fr-11), [QA15](#qa15), [QA23](#qa23), [QA24](#qa24) |
| <a name="f6"></a>F6 - Optional read flows | Employees see their own yearly allocations after role and ownership checks. Managers read saved approvals and rejections across employees. | The UI handles loading and errors independently of request history. A manager cannot select an employee for a separate history view. | [FR-08](#fr-08), [FR-10](#fr-10), [QA19](#qa19), [QA12](#qa12), [QA38](#qa38), [QA46](#qa46) |
| <a name="f7"></a>F7 - Sign out and error recovery | A CSRF-protected POST to the API clears the cookie. For failed changes, the UI uses ProblemDetails or a safe connection error and clears or refreshes the affected view. A conflict requires a new review rather than an automatic retry. | Response bodies and logs must not expose JWTs or secrets. The API uses 401, 403 or 409 as appropriate and returns safe server errors. | [FR-01](#fr-01), [NFR-12](#nfr-12), [QA34](#qa34), [QA35](#qa35), [QA45](#qa45), [QA47](#qa47) |

#### DFD implementation and verification gate

The candidate approved [D46](#d46)–[D49](#d49). [Issue #8 verification](#issue-8-authentication-verification) records the checks for authentication, CORS, CSRF, browser transport, and loopback exposure. [Issue #9 verification](#issue-9-employee-request-verification) and [#10 evidence](#issue-10-manager-endpoint-verification) cover employee and manager APIs. Browser authentication is covered by [#12 evidence](#issue-12-frontend-authentication-verification). Direct leave UI transport and recovery samples: [#13](#issue-13-employee-frontend-verification) and [#14 evidence](#issue-14-manager-frontend-verification). See remaining cross-cutting checks under [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) and [QA45](#qa45).

### 13.5 Design deliverables

| Diagram | Purpose | Status |
|---|---|---|
| Use case | Actors and user goals. | Reviewed in [13.1](#131-use-case-diagram) |
| ER | Database entities, relationships, keys and integrity constraints. | Approved in [13.2](#132-entity-relationship-diagram) |
| Class | Backend class responsibilities and relationships. | Approved boundaries in [13.3](#133-class-diagram) |
| Data flow | Movement of data between users, frontend, backend API and PostgreSQL. | Approved in [13.4](#134-data-flow-diagram) |
