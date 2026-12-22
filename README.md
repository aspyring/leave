# Leave Management

## Contents

1. [Product summary](#1-product-summary)
2. [Setup guide](#2-setup-guide)
3. [Journey map](#3-journey-map)
4. [Questions and answers](#4-questions-and-answers)
5. [Assumptions](#5-assumptions)
6. [Business rules](#6-business-rules)
7. [Priorities](#7-priorities)
8. [Requirements](#8-requirements)
9. [Risk register](#9-risk-register)
10. [Decision log](#10-decision-log)
11. [Definition of Done](#11-definition-of-done)
12. [System design](#12-system-design)
13. [Framework and technology choices](#13-framework-and-technology-choices)
14. [UI and user journey](#14-ui-and-user-journey)
15. [Verification plan](#15-verification-plan)
16. [Changes to the plan](#16-changes-to-the-plan)
17. [Task tracking and evidence](#17-task-tracking-and-evidence)
18. [Future ideas](#18-future-ideas)
19. [QA record](#19-qa-record)
20. [Defects, fixes and retests](#20-defects-fixes-and-retests)
21. [Status and limitations](#21-status-and-limitations)
22. [Effort and AI record](#22-effort-and-ai-record)

## 1. Product summary

<a name="how-the-application-works"></a>

I built this application for the Grubbs Co. Product Full Stack Engineer assessment. Employees request Annual or Sick leave, check yearly balances and cancel Pending requests. They can take full working days or a morning or afternoon. The calendar excludes weekends and recognised Mauritian public holidays.

Managers share a queue. They approve requests or reject them with a reason, then review past decisions in history. Employees can sign back in to see their own outcomes. Mailpit captures decision emails locally.

| Project | Details |
|---|---|
| Repository | [aspyring/leave](https://github.com/aspyring/leave) |
| Task board (GitHub Project) | [Leave Management System](https://github.com/users/aspyring/projects/2) (access may be restricted) |
| Initial plan snapshot | [Planning board](./docs/evidence/github-projects-board.jpg) - capture date unconfirmed |
| Pull request | [#28](https://github.com/aspyring/leave/pull/28) - see [evidence](#pull-request) |
| Submitted | Not submitted |

**Assessment status:** The [final regression](#qa20-final) found no outstanding application defect. [Delivery and handover evidence](#q20-handover) remains incomplete. See [candidate checks](#candidate-performed-manual-qa) and [submission readiness](#submission-readiness).

## 2. Setup guide

Use Git and Docker with Linux containers and Compose v2 or v5. The [verified Windows setup](./docs/evidence/Setup.md#infrastructure-verification) used Docker Desktop **4.102.0**, Engine **29.10.1** and Compose **v5.8.1**. The stack runs ASP.NET Core 10.0.15, Next.js 16.5.3, React 19.3.1, PostgreSQL 18.7 and Mailpit 1.35.1. Only host checks need the .NET SDK 10.0.404 and Node.js 24.13.0.

**Existing installation?** Startup applies migrations. Follow the [backup, restore and reconciliation procedure](./docs/Database-upgrade.md#upgrading-an-existing-database) before upgrading. For a fresh checkout, start below.

<a name="prerequisites"></a><a name="clone-and-configure"></a><a name="step-1"></a>

### Step 1. Clone the repository

```sh
git clone https://github.com/aspyring/leave.git
cd leave
```

<a name="step-2"></a><a name="step-3"></a>

### Step 2. Configure the environment

Copy the example with `Copy-Item .env.example .env` in PowerShell or `cp .env.example .env` on macOS/Linux. Set a new local `POSTGRES_PASSWORD` in the ignored `.env` file. Generate the signing key in PowerShell:

```powershell
$keyBytes = New-Object byte[] 32
$keyGenerator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $keyGenerator.GetBytes($keyBytes) } finally { $keyGenerator.Dispose() }
[Convert]::ToBase64String($keyBytes)
```

On macOS/Linux, run `openssl rand -base64 32`. Set `JWT_SIGNING_KEY` to the output in `.env`. Keep both secrets private. For a host-run API use `Authentication__SigningKey` instead.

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

<a name="build-and-start"></a>

### Step 3. Build and start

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
| Mailpit | [Open the local inbox](http://127.0.0.1:8025) using `127.0.0.1:8025`, not the application hostname. |

<a name="seeded-test-users"></a>

### Step 4. Sign in

For local testing, Compose defaults to the public password `LeaveDemo-Local-2026!` for these accounts unless you override it before seeding.

| Role | Email |
|---|---|
| Employee 1 | `employee1@example.test` |
| Employee 2 | `employee2@example.test` |
| Manager | `manager@example.test` |

Open [sign-in](http://localhost:3000/login). A fresh database has no requests. Use separate browser profiles for the two roles or sign out before switching accounts. Tabs in one profile share a session.

<a name="step-5"></a><a name="try-the-employee-interface"></a><a name="try-both-browser-workflows"></a>

### Step 5. Try approval and rejection

1. **Submit.** As Employee 1, select **New request**, Annual or Sick and **Full day**. Choose an available working date in 2026 or 2027, no earlier than today in Mauritius. Select **Use this day**, then **Submit request**. Note the Pending request number and balance.
2. **Approve.** As Manager, open that number in **Pending requests**, select **Approve** and **Confirm approval**. Check **Decision history**. Sign back in as Employee 1 and check the Approved status, manager ID and decision time. The balance should not fall again.
3. **Reject.** Submit another request as Employee 2. As Manager, select **Reject**, check that spaces alone are refused, then confirm with a synthetic reason. Verify the reason in **Decision history** and in Employee 2’s **My requests**. The reserved days should be available again.
4. **Optional cancellation.** As the owner, open a new Pending request, choose **Cancel request** and confirm. Refresh both dashboards: the owner should see Cancelled and the manager should no longer see it in the queue.

<a name="decision-emails-in-mailpit"></a><a name="leave-request-outcome-decision-emails-in-mailpit"></a>

### Step 6. Check Mailpit

Open [Mailpit](http://127.0.0.1:8025) ([viewer documentation](https://mailpit.axllent.org/docs/)) and match both messages to their request numbers and recipients. Compare the HTML, text and raw versions. Only the rejection should include a reason. **View my leave requests** requires the owner’s session. Submission and cancellation send nothing.

Use dummy data only. The inbox is shared and local, not external delivery. Keep it on `127.0.0.1`, not `localhost`: ports do not isolate the application cookie ([K3.8](#k3-8)).

<a name="tests"></a>

### Step 7. Run the tests

The [final regression](#q20-build) records the locked Release checks and counts. Use only the [isolated fixture](#q20-journeys) for the mutating browser run. The [load exercise](#q20-performance) requires a different empty stack.

For the browser checks, see [running the accessibility regression](./docs/evidence/Accessibility.md#running-the-accessibility-regression). The optional browser harness targets an isolated installation, not the default development ports.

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
cd ..
```

With Docker running in Linux-container mode, run the [D33](#d33) PostgreSQL-backed suite from the repository root. It starts its own disposable database; the Compose stack does not need to run. The [SMTP test](./backend.tests/MailpitIntegrationTests.cs) also starts a disposable Mailpit container with temporary loopback ports for the host test process. It never uses the development inbox.

```powershell
dotnet restore backend.tests/Leave.Api.Tests.csproj --locked-mode
dotnet test backend.tests/Leave.Api.Tests.csproj --no-restore -c Release
```

<a name="stop-and-reset"></a>

### Step 8. Stop and restart

```sh
docker compose down
docker compose up -d --wait --wait-timeout 120
```

Use the same Compose project and volumes to keep requests and messages. To restart running services without recreating them, use `docker compose restart`.

**Destructive reset — disposable data only.** Confirm the project with `docker compose ps`. Only if you intend to delete its database and captured emails, run `docker compose down -v` and repeat step 3. Never use this for a restart or an upgrade.

### Troubleshooting

- **Startup fails.** Check free ports, `docker compose ps`, the health URLs above and `docker compose logs backend`. Changing database credentials in `.env` does not update an existing volume. Rerunning the seed with `docker compose restart backend` does not overwrite existing passwords.
- **Sign-in fails.** Check the exact origin, cookie settings and API health. Use `localhost` for both application URLs. Rebuild after changing the browser API URL. If sign-out is uncertain, reload to verify the session.
- **A decision appears to be missing.** Refresh the queue and check history before retrying. A stale review requires reopening the current request. A missing email does not mean a decision failed. Start the core services with `docker compose up -d --build db backend frontend` and restore capture with `docker compose up -d mailpit`.

### Supporting references

<a name="authentication-api"></a><a name="employee-requests-api"></a><a name="manager-requests-api"></a><a name="mauritius-public-holidays"></a><a name="upgrading-an-existing-database"></a>

[API contracts and direct checks](./docs/API.md#authentication-api) · [Database upgrades](./docs/Database-upgrade.md#upgrading-an-existing-database) · [Holiday dates and official sources](./docs/Public-holidays.md#mauritius-public-holidays) · [Clean-checkout results](./docs/evidence/Setup.md#clean-checkout-verification)

<a name="31-journey-map"></a><a name="3-plan"></a>

## 3. Journey map

I confirmed [D1](#d1)–[D36](#d36) on 17 December 2026, before implementation. I’ve kept that plan here so you can compare the original [requirements](#8-requirements) with what was delivered. At that point, implementation, source checks and verification were still ahead. See [changes to the plan](#16-changes-to-the-plan) for later decisions and [scope boundaries](#scope-boundaries-and-open-decisions) for outstanding questions.

### Requirements traceability

```mermaid
flowchart TD
    J[User needs and journeys] --> Q[Questions and assumptions]
    Q --> R[Business rules]
    R --> F[Requirements and acceptance criteria]
    P[Priorities] --> F
    F --> S[Use cases and system design]
    K[Risk register] --> D[Decisions]
    D --> S
    S --> T[Tasks and pull requests]
    F --> V[Verification plan]
    K --> V
    V --> A[QA scenarios and evidence]
    T --> A
    A -->|Failure| B[Defect and fix]
    B -->|Retest| A
    A --> H[Submission readiness]
```

For example, [Q1](#q1) asks whether an employee can withdraw a request. [R13](#r13) limits cancellation to Pending requests. [FR-06](#fr-06) sets the acceptance criteria, [UC-05](#uc-05) identifies the actor, and [issue #15](https://github.com/aspyring/leave/issues/15) delivers the behaviour checked in [QA15](#qa15).

### Needs by role

Employees need to know whether leave is available, what a request will cost and how to find the outcome later. Managers need to identify outstanding requests and decide each one once. Both need a safe way to recover when the information on screen is no longer current.

| Step | Employee | Manager | What is saved |
|---|---|---|---|
| Sign in | Enter credentials; land on employee dashboard | Enter credentials; land on manager dashboard | Existing seeded identity; authenticated session established |
| Submit a request | Choose type and valid dates, review day count, submit; receive success feedback | - | Pending request and reservation for the requested year |
| Review pending requests | View own requests and their status; view yearly balances | Open shared pending queue and request details | No state change |
| Edit or cancel | Edit own pending request if editing is delivered; confirm cancellation | Reload details if another user changes the request | Valid edit or cancellation; reservation adjusted/restored if applicable |
| Decide (approve / reject) | - | Review current details, confirm decision; enter non-blank reason for rejection | Status, deciding manager, timestamp and rejection reason; approval keeps the reservation and rejection releases it |
| See the outcome later | Sign in again; see saved status and rejection reason where applicable | Review shared decisions by outcome | Existing decision remains available |
| Recover from failure | Correct validation errors; retry only where safe; sign in again on expiry | Reload and review after conflict; confirm again before deciding | Failed operations do not partially update requests or balances |

This map includes options under consideration at planning time. Compare the [delivered interface](#14-ui-and-user-journey) and [scope changes](#16-changes-to-the-plan).

<a name="32-open-questions-and-my-answers"></a>

## 4. Questions and answers

The answers describe the original plan. Later scope decisions are recorded in [changes to the plan](#16-changes-to-the-plan).

| # | Open question | My answer / assumption | Why |
|---|---|---|---|
| <a name="q1"></a>Q1 | Can an employee cancel a pending request? | Yes, while it is still pending. A decided request cannot be cancelled. | This lets employees withdraw a request they no longer need while keeping decided outcomes final. |
| <a name="q2"></a>Q2 | Do weekends and public holidays count as days taken? | I would exclude both weekends and Mauritian public holidays. The original MVP excluded only weekends; [holiday exclusion](./docs/evidence/Extensions.md#public-holiday-verification) followed. | Days taken should reflect the working days actually missed and we assume that weekends are not working days. |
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

<a name="33-assumptions"></a>

## 5. Assumptions

| ID | Assumption | Impact if wrong |
|---|---|---|
| <a name="a1"></a>A1 | The employees are assumed to qualify for 22 Annual and 15 Sick days per calendar year. These amounts are assessment defaults, not a full statutory entitlement calculation. | Eligibility, part-time calculations, accrual and accumulation could change actual entitlement. |
| <a name="a2"></a>A2 | Managers share one review queue: any manager can see and decide any pending request. | If managers were scoped to teams, the data model would need a manager-to-employee link and the API an extra check. |
| <a name="a3"></a>A3 | Mauritian public holidays are stored as a seeded list of dates for the years the exercise covers (2026 and 2027; [official sources and dates](./docs/Public-holidays.md#mauritius-public-holidays)). | Incorrect or incomplete seed dates would produce inaccurate day counts; unsupported years are rejected. |
| <a name="a4"></a>A4 | Three users are seeded: 2 employees and 1 manager, the minimum the brief requires. | The any-manager rule cannot be shown with a second manager; add a seeded user if needed. |

**Source for [A1](#a1).** The check on 17 December 2026 used only secondary summaries. On 19 December the agent checked pages 33–34 of the Ministry of Labour's [Workers’ Rights Act 2019, consolidated as at 9 August 2025](https://labour.govmu.org/Documents/Legislations/THE%20WORKERS%20RIGHTS%20Act%202019/A%20Consolidated%20Version%20of%20the%20Workers%27%20Rights%20Act%202019%20as%20at%209%20August%202025.pdf). The [official legislation portal](https://lawsofmauritius.govmu.org/portal/viewlegislationdocument/web/?docnumber=QWN0IDIwIG9mIDIwMTk%3D&doctitle=&doctype=act) was also consulted. For qualifying workers other than part-time workers, sections 45(1) and 46(1)(a) provide 20 working days of annual leave and 15 working days of sick leave on full pay respectively, after twelve consecutive months with the same employer, for subsequent qualifying twelve-month periods. Section 45(2) provides two additional days. Grouping those with Annual leave is an assessment choice.

**Limits of the comparison.** The application uses calendar years, not service anniversaries. It omits shorter periods of leave, earlier monthly entitlement and pro-rata calculations (sections 45(3)–(5) and 46(2)–(3)). It does not model payment or accumulation of unused annual leave under section 45(8). In particular, the no-carry-over rule differs from the accumulation of unused sick leave under section 46(1)(b) and its use under section 46(4). Other enactments, agreements and awards may apply under section 45(11). The review did not establish the effect of every later amendment or sector-specific instrument through December 2026. This is not a claim of statutory compliance.

<a name="34-proposed-rules"></a>

## 6. Business rules

### Original rules and later additions

These are proposals for the exercise, not company policy. The role, state, date and integrity rules are mandatory. The following conditions explain which parts depend on optional features. See [priorities](#7-priorities) and [requirements](#8-requirements).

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

<a name="7-rules-and-assumptions"></a>

### Rules in force

The table maps delivered behaviour to verification. The shared history in [R12](#r12) is separate from the queue. Editing ([R11](#r11)) was removed from scope by [D63](#d63); cancellation and a new submission are separate actions. The notification rules [R21](#r21) and [R22](#r22) apply to local capture only.

| ID | Rule or assumption | Enforced where | Tested by (QA ID) |
|---|---|---|---|
| [R1](#r1), [R12](#r12) | Any manager may review and decide a Pending request from either employee. Approved and Rejected requests appear in shared history. | Protected UI, API role and current-manager checks | [QA4](#qa4), [QA8](#qa8), [QA12](#qa12), [history checks](./docs/evidence/Extensions.md#manager-history-verification) |
| [R2](#r2) | Rejection requires a non-blank, NUL-free reason. The API trims it. | Confirmation dialog, API and database constraints | [QA3](#qa3), [QA13](#qa13) |
| [R5](#r5), [R13](#r13), [R15](#r15), [R18](#r18), [R19](#r19) | Only the owner can cancel Pending leave. The system retains the cancelled record, releases the dates and removes it from manager review. | [Confirmation](./frontend/src/components/cancellation-dialog.tsx), [service](./backend/Leave/LeaveRequestService.cs) and PostgreSQL | [QA15](#qa15), [QA17](#qa17), [#15 evidence](./docs/evidence/Implementation.md#issue-15-cancellation-verification) |
| [R14](#r14), [R18](#r18), [R19](#r19) (decisions) | The API checks the reviewed version while holding the employee lock. It saves the manager ID, timestamp, outcome and new version together. | [UI](./frontend/src/components/decision-dialog.tsx), [API](./backend/Leave/LeaveRequestService.cs) and PostgreSQL | [QA14](#qa14), [QA29](#qa29), [#14 evidence](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification) |
| [R3](#r3), [R4](#r4), [R7](#r7), [R17](#r17) | Each employee has 22 Annual and 15 Sick days per supported year. Submission reserves days. Approval leaves availability unchanged. Rejection or cancellation restores the original duration. | [Balance service](./backend/Leave/LeaveBalanceService.cs) and [employee display](./frontend/src/components/leave-balances.tsx) | [QA19](#qa19), [QA20](#qa20), [QA38](#qa38), [QA49](#qa49) |
| [R5](#r5), [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20) | The API rejects past start dates, active overlaps and ranges that span years or contain no working days. It uses the Mauritius business date, date-only values and UTC timestamps. New requests exclude weekends and [public holidays](#fr-09) once, without shortening the overlap period. | Submission API and database constraints | [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |
| [R9](#r9) | The [calendar](./docs/Public-holidays.md#mauritius-public-holidays) covers 2026 and 2027. The API rejects other years before checking for zero working days. | Employee calendar and submission endpoints | [QA21](#qa21), [QA22](#qa22) |
| [R5](#r5), [R10](#r10) | Morning and Afternoon each cost 0.5 on one working date. Only opposite halves may share a date, even across leave types. | [Calculator](./backend/Leave/LeaveCalculator.cs), [form](./frontend/src/components/leave-form.tsx) and existing duration constraint | [QA17](#qa17), [QA25](#qa25), [QA39](#qa39) |
| [R8](#r8), [R15](#r15) | Only employees can use employee endpoints, and only their own requests are returned. | API policy and owner-scoped queries | [QA5](#qa5), [QA11](#qa11) |
| [R18](#r18), [R19](#r19) (creation) | The API locks the employee row before the final checks and saves the Pending request at version 1 in the same transaction. | Submission API and PostgreSQL | [QA1](#qa1), [QA39](#qa39) |
| [R21](#r21), [R22](#r22) | Only committed manager decisions trigger best-effort email. | Manager controller and notification service | [QA50](#qa50)–[QA55](#qa55) |

The calculation must always satisfy `remaining_days = allocated_days - sum(days_taken of matching Pending or Approved requests)` for each employee, leave type and requested year. Use `start_date`, not the submission timestamp, because a December submission can reserve leave in January. Rejected and Cancelled requests remain in history but do not consume days.

<a name="35-priorities"></a>

## 7. Priorities

My first priority was to get one request all the way through the system. A successful submission alone would not tell me whether a manager could act on it or whether the employee could see the result after signing in again. I wanted both approval and rejection to work before adding balances or holiday calculations.

| Priority | Items |
|---|---|
| Must have | Both roles can sign in. Employees can submit a request, cancel it while pending and return to see the saved decision. Managers can approve or reject requests. The system records who decided and when, excludes weekends from the duration and starts locally with Docker. |
| Should have | Leave balance, then public-holiday exclusion, in that order of importance; manager history of decided requests; high-risk automated API tests and lightweight performance checks. Mandatory quality and manual QA requirements remain Must. |
| Could have | Half days and [local decision emails](#fr-13) were delivered. On 22 December I dropped [pending edits](#fr-11) from this assessment ([D63](#d63)). |
| Future ideas (not committed) | A manager views the leave history of a selected employee. Track separately in [section 18](#18-future-ideas). |

<a name="39-requirements"></a>

## 8. Requirements

These requirements define the planned scope, not completed functionality. The assessment brief is the source of mandatory delivery constraints; the [open questions](#4-questions-and-answers), [assumptions](#5-assumptions), [proposed rules](#6-business-rules) and [decision log](#10-decision-log) define the candidate's product choices. See [priorities](#7-priorities) for the delivery order.

**Priority:** Must = essential; Should = deliver after the essential workflow; Could = first to defer if time is limited. Numbers in parentheses preserve the agreed order for balance, holidays, editing and half days. Requirements for deferred features apply only if those features are delivered. Every requirement has planned acceptance checks and links to the [QA record](#19-qa-record); a link is not evidence of a passing test.

### Functional requirements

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
| <a name="fr-10"></a>FR-10<br>Should | The system shall allow managers to view approved and rejected request history.<br>**Acceptance:** Decided requests leave the pending queue and appear in history. | [Q12](#q12); [R12](#r12)<br>**Checks:** [QA12](#qa12); [#47](https://github.com/aspyring/leave/issues/47) [history verification](./docs/evidence/Extensions.md#manager-history-verification) |
| <a name="fr-11"></a>FR-11<br>Could (3) | The system shall allow employees to edit their own pending requests, revalidate the changes and adjust any existing reservation.<br>**Acceptance:** Valid edits persist; invalid edits leave the request and balance unchanged; other owners and terminal requests are blocked. | [Q11](#q11); [R11](#r11); [D9](#d9)<br>**Checks:** [QA23](#qa23), [QA24](#qa24) |
| <a name="fr-12"></a>FR-12<br>Could (4) | The system shall support single-day morning or afternoon leave in 0.5-day increments.<br>**Acceptance:** Opposite halves may coexist; matching halves or a full day overlap; half-day multi-date or non-working-day requests are rejected. | [Q7](#q7), [Q10](#q10); [R10](#r10); [D7](#d7), [D8](#d8)<br>**Checks:** [QA25](#qa25) |
| <a name="fr-13"></a>FR-13<br>Could (5) | After a manager decision, notify the owning employee by email.<br>**Acceptance:** With local capture available, Mailpit shows the correct recipient, saved decision, duration, period, manager, Mauritius time, balance effect, dashboard link and rejection reason only where applicable. | [IDEA-01](#idea-01); [R21](#r21), [R22](#r22); [D57](#d57)–[D59](#d59)<br>**Checks:** [QA50](#qa50)–[QA55](#qa55) |

### Non-functional requirements

| Requirement and priority | Expected behaviour and acceptance criteria | Source and verification |
|---|---|---|
| <a name="nfr-01"></a>NFR-01<br>Must | The application shall use separate Next.js frontend and ASP.NET Core API services with PostgreSQL as the durable data store; backend controllers, services and EF Core shall have separate responsibilities. The browser shall call ASP.NET Core directly, with no Next.js forwarding or business logic.<br>**Acceptance:** A complete browser-to-API-to-database workflow is verified. The code review confirms the agreed layer boundaries. | Brief §4; [D1](#d1); [D26](#d26); [D42](#d42)–[D45](#d45); [D46](#d46)<br>**Checks:** [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA9](#qa9), [QA42](#qa42) |
| <a name="nfr-02"></a>NFR-02<br>Must | The repository shall provide separate Dockerfiles, root compose.yaml, example configuration, migrations and repeatable dummy seed data for at least two employees and one manager; compatible versions shall be pinned and strict TypeScript enabled. Frontend and API host ports shall be loopback-only; PostgreSQL shall have no published host port.<br>**Acceptance:** A clean clone starts using the documented commands; restart/reseed does not duplicate users or reset existing data; dependency and type checks pass. | Brief §4, §10; [D24](#d24), [D25](#d25), [D49](#d49)<br>**Checks:** [QA26](#qa26), [QA27](#qa27), [QA41](#qa41) |
| <a name="nfr-03"></a>NFR-03<br>Must | Normal container restarts shall preserve users, requests, decisions and any implemented balances.<br>**Acceptance:** Restart without removing volumes and compare stored records. | Brief §4; [R14](#r14)<br>**Checks:** [QA9](#qa9): [agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) and [candidate persistence check](#candidate-manual-qa--data-persistence) |
| <a name="nfr-04"></a>NFR-04<br>Must | The API shall enforce authentication, role and ownership checks independently of the UI; credentials and secrets shall be protected. JWTs shall not be exposed to browser JavaScript; ASP.NET Core shall manage the JWT cookie, restrict credentialed CORS to the exact configured frontend origin, and reject unsafe requests without the exact trusted Origin and required custom header (including sign-in and sign-out).<br>**Acceptance:** Anonymous and invalid/expired-token calls to protected resources, wrong-role calls and cross-owner calls fail; sign-in remains accessible to guests. Inspect password hashing, cookie flags, CORS, CSRF rejection without mutation, and repository configuration. | Brief §5; [R1](#r1), [R8](#r8), [R15](#r15); [D11](#d11); [D46](#d46)–[D49](#d49)<br>**Checks:** [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA10](#qa10), [QA11](#qa11), [QA15](#qa15), [QA28](#qa28), [QA34](#qa34), [QA35](#qa35); [QA48](#qa48) (browser UI only) |
| <a name="nfr-05"></a>NFR-05<br>Must | The API shall enforce validation and atomic state transitions using employee-level row locks and request version checks, preventing conflicting or repeated decisions and, when balances are implemented, overspending or duplicate restoration.<br>**Acceptance:** Concurrent decisions or submissions cannot corrupt state or create active overlaps; stale decisions return HTTP 409; failed updates do not change persisted data. | Brief §6; [D21](#d21), [D22](#d22)<br>**Checks:** [QA8](#qa8), [QA20](#qa20), [QA24](#qa24), [QA29](#qa29), [QA39](#qa39) |
| <a name="nfr-06"></a>NFR-06<br>Must | The interface shall be desktop-first and responsive across desktop and tablet widths, with selected WCAG 2.2 AA accessibility criteria, role-specific dashboards with a shared layout, inline validation, success toasts, persistent errors, confirmation dialogs for terminal actions and loading/empty states.<br>**Acceptance:** Both roles can navigate by keyboard; focus is visible, labels are associated with inputs, contrast meets applicable AA criteria, statuses are not colour-only, errors identify fields, and dialogs manage focus. Check desktop and tablet layouts, role-specific navigation, safe retry, disabled duplicate-submit controls during mutations and conflict/session-expiry recovery. Full WCAG compliance is not claimed. | Brief §6; [D28](#d28), [D30](#d30), [D31](#d31)<br>**Checks:** [QA30](#qa30), [QA44](#qa44), [QA46](#qa46), [QA47](#qa47) |
| <a name="nfr-07"></a>NFR-07<br>Must | UI, API and database behaviour shall remain consistent, with the API authoritative for access, validation, day counts and saved outcomes; use date-only leave dates and UTC timestamps displayed in Mauritius time.<br>**Acceptance:** Compare displayed values and statuses with API responses and persisted records. | Brief §6, §8; [D23](#d23)<br>**Checks:** [QA1](#qa1), [QA2](#qa2), [QA3](#qa3), [QA7](#qa7), [QA18](#qa18), [QA40](#qa40) |
| <a name="nfr-08"></a>NFR-08<br>Must | The delivery shall be traceable through risk-driven ordered tasks, dated progress evidence, incremental commits and at least one reviewed and merged pull request.<br>**Acceptance:** Inspect the linked board, initial and progress evidence, commit history, PR validation, task completion evidence, and evidence that future ideas and deferred scope are tracked separately. | Brief §7, §10; [D32](#d32), [D35](#d35)<br>**Checks:** [QA31](#qa31) |
| <a name="nfr-09"></a>NFR-09<br>Must | The root README shall document setup, decisions, executed manual QA, defects, retests, limitations, effort and AI contributions, and link supporting evidence.<br>**Acceptance:** Review the README and evidence against the submission readiness checklist; verify setup from a clean clone, record incremental and final manual QA, and distinguish actual effort from the planning budget and untested work. | Brief §8, §10; [D34](#d34), [D35](#d35), [D36](#d36)<br>**Checks:** [QA26](#qa26), [QA32](#qa32) |
| <a name="nfr-10"></a>NFR-10<br>Should | High-risk API rules should have repeatable integration tests using xUnit, WebApplicationFactory and real PostgreSQL Testcontainers; frontend QA remains manual.<br>**Acceptance:** Run the documented test command against isolated PostgreSQL fixtures; record observed results and disclose omitted coverage. See [automated API integration tests](#automated-api-integration-tests). | [D10](#d10), [D33](#d33); Brief §9<br>**Checks:** [QA33](#qa33) |
| <a name="nfr-11"></a>NFR-11<br>Should | The application should respond promptly under lightweight local load.<br>**Acceptance:** After startup, with 1,000 leave requests and 10 concurrent authenticated users, target API p95 at or below 500 ms, typical page loading within 2 seconds and no unexpected server errors. Record machine, workload and measurement method. | [D27](#d27)<br>**Checks:** [QA43](#qa43) |
| <a name="nfr-12"></a>NFR-12<br>Must | The API shall use centralised exception handling, consistent ProblemDetails responses and structured ILogger console logging with request correlation identifiers; the UI shall show actionable errors without exposing stack traces.<br>**Acceptance:** Verify expected HTTP statuses and inspect Docker logs for startup, migration/seed failure, authentication failure, submission, decision, conflict and unexpected exception events; no passwords, JWTs or sensitive leave reasons appear in logs. | [D29](#d29)<br>**Checks:** [QA45](#qa45) |

### Scope boundaries and open decisions

- Employee-specific manager leave history remains a [future idea](#idea-02). [Decision email](#fr-13) is local capture only. General manager decision history implements [FR-10](#fr-10) (Should). Deployment, a separate mobile experience and a custom design system are not required by the brief.
- The [assessment allocations](#a1) have a dated statutory reference. The [calendar](./docs/Public-holidays.md#mauritius-public-holidays) records dated notices and the outstanding moon-sighting qualification ([A3](#a3)).
- Supported major versions are confirmed in [D24](#d24); the plan required compatible patch versions and Docker image tags to be verified and pinned during initialisation (see [QA41](#qa41)). Concurrency and date/time conventions are confirmed in [D21](#d21), [D22](#d22) and [D23](#d23). Zero-working-day and cross-year requests are rejected ([D19](#d19)–[D20](#d20)). Allocations and holiday coverage both apply to 2026 and 2027.
- **Allocation coverage:** Only years with seeded allocations have a balance available (2026 and 2027 only, under [D50](#d50)); requests without an allocation must not be silently accepted or invent an allocation. Existing feature priorities remain unchanged.
The [test commands](#tests) and [measured workload](#q20-performance) record the verification approach used.
- Local performance targets are confirmed as Should-have in [NFR-11](#nfr-11); they are not a production service-level agreement. No availability percentage is specified.
See [changes to the plan](#16-changes-to-the-plan) for departures from this baseline.

<a name="36-risks"></a>

## 9. Risk register

I used likelihood and impact to decide where to spend time first ([D32](#d32)). For example, a request could look correct on screen even if two managers were able to decide it at the same time. That risk calls for a test with competing decisions, not just a successful approval.

The ratings are estimates, not measured probabilities. The register separates possible failures from accepted limitations. [Section 20](#20-defects-fixes-and-retests) records defects that actually occurred. A passing test covers only the conditions tested.

| Risk and consequence | Likelihood / impact | Mitigation and verification | Remaining exposure |
|---|---|---|---|
| <a name="k1"></a>K1 - Running out of time could leave the core workflow or its verification incomplete. | High / High | Deliver Must-have requirements first; defer optional scope explicitly. See [priorities](#7-priorities). | Optional work remains deferred; see [current limitations](#known-limitations). |
| <a name="k2"></a>K2 - If Docker fails on a clean checkout, a reviewer cannot run the application. | Medium / High | Establish Compose early; repeat the clean-clone check ([QA26](#qa26)). The [candidate persistence check](#candidate-manual-qa--data-persistence) passed after both a restart and container recreation with the same volume ([QA9](#qa9)); volume loss and backup/restore were not tested. | A clean start on one machine does not guarantee the same result elsewhere. |
| <a name="k3"></a>K3 - An authentication or authorisation error could expose private leave details or allow an unauthorised decision. | Medium / High | Enforce backend role and ownership checks, secure cookies and CSRF protection; see [authentication sub-risks](#k3--authentication-and-authorization) and [NFR-04](#nfr-04). | Local exceptions and token expiry limits remain; see the individual risks below. |
| <a name="k4"></a>K4 - Concurrent requests could overlap or, once balances exist, spend the same allowance twice. | Medium / High | Use transactions and employee-level locks ([D21](#d21), [QA20](#qa20), [QA39](#qa39)). | The agent verified competing reservations and restorations in [balance QA](./docs/evidence/Extensions.md#leave-balance-verification). Direct database writes bypass the lock protocol. |
| <a name="k5"></a>K5 - A manager could decide a request after the employee has changed or cancelled it. | Medium / High | Require the reviewed version and return HTTP 409 on conflict ([D22](#d22), [QA24](#qa24), [QA29](#qa29)). | The cancellation race was tested, but the edit race was not. |
| <a name="k6"></a>K6 - An incorrect holiday list could cause the application to deduct too many or too few days. | Medium / Medium | Verify official holiday dates and test supported years and boundaries ([QA21](#qa21), [QA22](#qa22)). | The [source comparison and failure tests](./docs/evidence/Extensions.md#public-holiday-verification) passed. Future amendments and the [provisional date](#d53) still require review. |
| <a name="k7"></a>K7 - Incorrect annual allocations could give employees the wrong entitlement. | Medium / High | Verify the statutory source; document simplified eligibility and yearly allocation assumptions ([assumptions](#5-assumptions), [QA38](#qa38)). | The figures were checked against a dated consolidation. Later changes and eligibility remain outside this check ([A1](#a1)). |
| <a name="k7-1"></a>K7.1 - Initialisation could omit or double-count existing consumption. | Medium / High | Under [K7](#k7), compare stored values with persisted active durations. The agent tested upgrades, conflicting records and repeated startup ([QA49](#qa49)). | A genuine excess or mismatch needs investigation and approval, not automatic repair ([D51](#d51), [D52](#d52)). |
| <a name="k7-2"></a>K7.2 - A request could use the wrong year or type. | Medium / High | Under [K7](#k7), use the original employee, leave type and requested year. The agent checked both years and types ([QA38](#qa38)). | Any later edit must transfer a reservation in the same transaction ([R11](#r11)). |
| <a name="k8"></a>K8 - Learning unfamiliar libraries could delay delivery. | Medium / Medium | Use familiar C# and React foundations; time-box learning and minimise dependencies ([D24](#d24), [D26](#d26)). | The builds passed ([QA41](#qa41)), but maintenance still requires familiarity with the stack. |
| <a name="k9"></a>K9 - Too little time for QA could leave defects undetected. | Medium / High | Test incrementally and reserve a final QA block; prioritise mandatory manual QA ([verification plan](#15-verification-plan)). | The [final regression](#qa20-final) supplements but does not complete the [candidate checklist](./docs/evidence/MVP.md#risk-review-and-release-gate). |
| <a name="k10"></a>K10 - Outdated documentation could mislead reviewers about setup or delivered features. | Medium / High | Keep requirement and QA IDs linked; review diagrams, shipped rules, evidence and setup before submission ([QA32](#qa32)). | Final reconciliation is outstanding. |
| <a name="k11"></a>K11 - If the candidate cannot explain AI-generated code, they may struggle to maintain it or change it during the interview. | Medium / High | Review generated changes, explain key flows and practise a small change; record AI contributions and checks ([section 22](#22-effort-and-ai-record)). | The contribution record is not evidence of candidate understanding. |
| <a name="k12"></a>K12 - A committed decision may lose its email if the process stops or SMTP fails. | Medium / Medium | Keep the dashboard authoritative, bound the attempt and record failures ([R22](#r22)). | [QA54](#qa54) verified failures. The [manager outage check](#q20-mail) confirmed the saved outcome. There is no durable recovery after interruption. |

<a name="k3--authentication-and-authorization"></a>

<a name="k3--authentication-and-authorisation"></a>

### [K3](#k3) - Authentication and authorisation

These sub-risks cover [authentication (#8)](./docs/evidence/Implementation.md#issue-8-authentication-verification), [employee leave endpoints (#9)](./docs/evidence/Implementation.md#issue-9-employee-request-verification), [manager endpoints (#10)](./docs/evidence/Implementation.md#issue-10-manager-endpoint-verification) and [#12 evidence](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification). Ratings refer to the assessment environment. Role checks determine which actions an account may perform. Ownership checks restrict which records an employee can use. Ratings show likelihood first, then impact. These are possible failures, not [confirmed defects](#20-defects-fixes-and-retests).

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

### Issue [#9](https://github.com/aspyring/leave/issues/9) transaction and date sub-risks

| Risk (likelihood/impact) | Controls and remaining exposure | Verification |
|---|---|---|
| <a name="k4-1"></a>K4.1 (Medium/High)<br>A lock timeout or failed write could interrupt a change and leave data inconsistent (under [K4](#k4)) | Keep transactions short and retain the three-second command timeout. Roll back on failure, distinguish conflicts from infrastructure errors and avoid blind retries. Sustained contention can still return 500. Direct DB writes or a future writer skipping the shared employee lock can bypass overlap protection. | Implemented and verified: coordinated lock wait, timeout, injected write failure and subsequent successful requests.<br>[D21](#d21), [D29](#d29), [D33](#d33); [NFR-05](#nfr-05), [NFR-12](#nfr-12); [R5](#r5), [R18](#r18); [QA33](#qa33), [QA39](#qa39), [QA45](#qa45) |
| <a name="k6-1"></a>K6.1 (Medium/High)<br>An incorrect weekday or business date could change the duration or reject a valid start date (related to [K6](#k6); holiday risk unchanged) | Use a pure working-day calculator, derive the Mauritius business date from a replaceable clock and reject dates that map to infinity. The app still depends on time zone data; the [holiday tests](./docs/evidence/Extensions.md#public-holiday-verification) cover coincident dates, weekend exclusions and browser consistency. | Implemented and verified: weekday, boundary, controlled-clock and persisted-date tests.<br>[D19](#d19), [D20](#d20), [D23](#d23), [D43](#d43); [FR-07](#fr-07), [NFR-07](#nfr-07); [R6](#r6), [R16](#r16), [R17](#r17), [R20](#r20); [QA16](#qa16), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA40](#qa40) |

The [implementation-stage reviews](./docs/evidence/Risk-reviews.md) record how the API and browser changes addressed these risks.

<a name="4-decision-log"></a>

## 10. Decision log

These are the choices I made or confirmed during planning and design. The dates show when I made each decision, not when the feature became available. The verification column links to the planned checks. For what actually ran, see [the regression results](./docs/evidence/MVP.md#mandatory-mvp-regression) and [balance verification](./docs/evidence/Extensions.md#leave-balance-verification).

| Decision and date | Choice and rationale | Alternative considered and effect of the choice | Verification |
|---|---|---|---|
| <a name="d1"></a>D1<br>2026-12-17 | Use ASP.NET Core (C#) for the backend and Next.js with React for the frontend.<br>**Why:** I already work with C# and React. I wanted to be able to explain and change the code during the interview rather than spend part of the seven days learning Django. | **Alternative:** Django (Python) for the backend; Vite + React for the frontend.<br>**Effect:** The choice affects delivery speed and reliability rather than user behaviour. | Verify Docker Compose startup from a clean checkout ([QA26](#qa26)); not yet executed when this decision was recorded. See [later evidence](./docs/evidence/Setup.md#clean-checkout-verification) |
| <a name="d2"></a>D2<br>2026-12-17 | Support annual and sick leave. The proposed allocations of 22 and 15 days respectively are provisionally based on the Workers’ Rights Act 2019 as amended.<br>**Why:** The proposed figures reflect a Mauritian workplace, but the primary source still needs checking ([A1](#a1)). | **Alternative:** One generic leave type; invented amounts.<br>**Effect:** If balances are delivered, employees will see a separate balance for each type. | See [section 19](#19-qa-record): [QA19](#qa19), [QA38](#qa38) |
| <a name="d3"></a>D3<br>2026-12-17 | Any manager can decide any pending request.<br>**Why:** A shared queue lets a manager pick up any pending request without needing a reporting structure. | **Alternative:** Only the employee's assigned manager decides.<br>**Effect:** Managers see every pending request. | Verify access rules in [QA4](#qa4) and [QA12](#qa12) |
| <a name="d4"></a>D4<br>2026-12-17 | Exclude weekends and Mauritian public holidays from the day count.<br>**Why:** Only working days missed should count as leave. | **Alternative:** Weekends only.<br>**Effect:** Excluding holidays requires a seeded list and reduces the count when a holiday falls on a weekday. | See [section 19](#19-qa-record): [QA18](#qa18), [QA21](#qa21) |
| <a name="d5"></a>D5<br>2026-12-17 | Reserve days on submission and restore them on rejection or cancellation.<br>**Why:** If someone has three days left, two pending requests for two days each should not both be accepted. Waiting until approval would leave the same days available twice. | **Alternative:** Deduct only when approved.<br>**Effect:** The available balance would fall on submission rather than approval. | See [section 19](#19-qa-record): [QA19](#qa19), [QA20](#qa20) |
| <a name="d6"></a>D6<br>2026-12-17 | Only accept dates inside the years that have seeded public holidays.<br>**Why:** Rejecting unsupported years avoids silently counting holidays as working days. | **Alternative:** Count weekends only outside those years.<br>**Effect:** A request far in the future is rejected with a clear message. | See [section 19](#19-qa-record): [QA22](#qa22) |
| <a name="d7"></a>D7<br>2026-12-17 | Half days are supported (0.5 of a working day).<br>**Why:** Half days reflect how employees take leave. | **Alternative:** Full days only.<br>**Effect:** Balances move in half-day steps; overlap checks work at half-day level. | See [section 19](#19-qa-record): [QA25](#qa25) |
| <a name="d8"></a>D8<br>2026-12-17 | Allow a half day only for a single date, either morning or afternoon.<br>**Why:** Restricting half days to a single date simplifies counting and overlap checks. | **Alternative:** Half days at the start or end of a multi-day range.<br>**Effect:** A multi-day request always covers whole days. | See [section 19](#19-qa-record): [QA25](#qa25) |
| <a name="d9"></a>D9<br>2026-12-17 | Employees can edit a request while it is pending.<br>**Why:** Employees can correct a mistake in one step. | **Alternative:** Cancel and resubmit only.<br>**Effect:** Edits are re-validated and the reserved balance is adjusted. | See [section 19](#19-qa-record): [QA23](#qa23), [QA24](#qa24) |
| <a name="d10"></a>D10<br>2026-12-17 | Combine manual QA with a small set of automated API tests.<br>**Why:** I wanted to check the journey as a user would see it and have a quick way to repeat the riskier API checks after a change. | **Alternative:** Manual QA only.<br>**Effect:** Users benefit indirectly from more reliable workflows. | See [section 19](#19-qa-record): [QA33](#qa33) |
| <a name="d11"></a>D11<br>2026-12-17 | Use API-issued JWTs for sign-in. [D47](#d47) specifies how the cookie carries the token.<br>**Why:** The API can verify each request without storing a server session, which also simplifies direct testing. | **Alternative:** Traditional cookie-based server session.<br>**Effect:** Users sign in again when the token expires, about 1 hour after signing in. | See [section 19](#19-qa-record) (anonymous, wrong role, invalid token): [QA4](#qa4), [QA6](#qa6), [QA10](#qa10), [QA34](#qa34) |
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
| <a name="d32"></a>D32<br>2026-12-17 | Deliver in stages, using an expanded risk register to decide what to tackle first.<br>**Why:** I used the register to identify what could break the core journey and how to check it. This left time to test both outcomes before taking on optional features. | **Alternative:** Critical risks only.<br>**Effect:** A coherent core journey takes precedence over optional features. | [risk register](#9-risk-register), [QA31](#qa31), [QA32](#qa32) |
| <a name="d33"></a>D33<br>2026-12-17 | Use xUnit, WebApplicationFactory and PostgreSQL Testcontainers for API tests. Check the frontend manually.<br>**Why:** I needed to know what PostgreSQL would actually do when two operations waited for the same row. A test of the calculation alone could not tell me whether the transaction and lock worked. | **Alternative:** Dedicated PostgreSQL test database; Playwright; manual QA only.<br>**Effect:** The plan improves regression coverage without committing a browser suite. Later Playwright runs used temporary scripts. | [QA33](#qa33), [QA29](#qa29), [QA39](#qa39) |
| <a name="d34"></a>D34<br>2026-12-17 | Check the frontend, API and database manually during development and repeat the core checks in a final regression.<br>**Why:** Early checks expose integration defects and provide the end-to-end evidence the brief requires. | **Alternative:** Concentrate QA at the end.<br>**Effect:** More reliable cross-role workflows and failure recovery. | [verification plan](#15-verification-plan), [QA32](#qa32) |
| <a name="d35"></a>D35<br>2026-12-17 | Apply a Definition of Done to each task and a separate readiness checklist before submission.<br>**Why:** Each task needs evidence of completion, not just a final checklist. | **Alternative:** Submission checklist only.<br>**Effect:** Reduces incomplete or unverified functionality. | [Definition of Done](#11-definition-of-done), [QA31](#qa31), [QA32](#qa32) |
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
| <a name="d53"></a>D53<br>2026-12-21 | Use the officially published provisional date of 10 March 2027 for Eid-Ul-Fitr and label it separately from the name.<br>**Why:** Omitting it would contradict the published calendar. | **Alternative:** Wait for confirmation.<br>**Effect:** Review official confirmation and apply any [correction](./docs/Public-holidays.md#mauritius-public-holidays) explicitly. | [A3](#a3), [K6](#k6), [QA21](#qa21) |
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

<a name="definition-of-done"></a>

## 11. Definition of Done

Task-level criteria ([D35](#d35)): complete each applicable check before moving an issue to Done. For a documentation-only task, code and runtime checks may be inapplicable; explain any omitted checks in the issue.

- [ ] Acceptance criteria are satisfied, with relevant FR/NFR and QA IDs referenced.
- [ ] Code is reviewed and understood; relevant tests are executed and observed results recorded.
- [ ] Authorisation and validation are checked where applicable.
- [ ] Documentation and diagrams are updated where affected.
- [ ] Changes are committed with a meaningful message; issue and project status are updated.

These are a reusable task template, not the status of a particular issue. The assessment-level checks are in [submission readiness](#submission-readiness).

<a name="13-system-design"></a>

## 12. System design

I reviewed and confirmed four diagrams: use case, entity relationship (ER), class and data flow. They describe the design I approved, including optional features. The diagrams alone do not show which parts have been implemented.

I removed the state diagram in [#4](https://github.com/aspyring/leave/issues/4#event-39762720395); the [business rules](#6-business-rules), lifecycle constraints and their QA checks remain unchanged. I confirmed the ER, class and data flow design choices in [D37](#d37)–[D49](#d49).

<a name="131-use-case-diagram"></a>

### 12.1 Use case diagram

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

Keep this model consistent with the [requirements](#8-requirements), [journey](#14-ui-and-user-journey) and [QA record](#19-qa-record). The use case model was reviewed before ER design; see the QA record for executed checks. Update the model if optional scope is deferred or the shipped implementation differs.

<a name="132-entity-relationship-diagram"></a>

### 12.2 Entity relationship diagram

The email change adds no application entity. The existing request, owner and deciding manager supply the content. Mailpit's separate capture file is not an application delivery ledger ([D58](#d58)).

**Relational model - candidate-approved design choices.** The [balance migration](./backend/Data/Migrations/20261219004915_AddLeaveBalances.cs) now implements the balance table. The [holiday migration](./backend/Data/Migrations/20261220231420_AddPublicHolidays.cs) implements the shared calendar. See the [use cases](#121-use-case-diagram), [business rules](#6-business-rules) and [requirements](#8-requirements).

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
| `public_holidays` | One row per official holiday date, with its name; dates for 2026 and 2027, [checked against the notices](./docs/Public-holidays.md#mauritius-public-holidays). | Should ([FR-09](#fr-09)) | [FR-09](#fr-09), [D18](#d18) |

All fields shown are required except the three decision-related fields explicitly marked nullable. `decimal` denotes PostgreSQL `numeric(5,1)` / C# `decimal`, not floating-point arithmetic. `date` maps to C# `DateOnly`; `timestamptz` stores UTC instants.

Generated bigint IDs, email sign-in, the separate leave-type lookup, final decision fields on the request, and stored allocation/remaining values are confirmed design choices (see [D37](#d37)–[D40](#d40)). The [EF Core mapping](./backend/Data/AppDbContext.cs) uses the approved composite key. See the [PostgreSQL checks](./docs/evidence/Extensions.md#leave-balance-verification).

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

**Approval and implementation boundary:** the candidate confirmed generated bigint IDs, email login, a separate leave-type reference table, decision metadata on the request, stored allocated and remaining days, and inclusive calendar-range overlap checks. The original design review did not execute migrations. The [later checks](./docs/evidence/Extensions.md#leave-balance-verification) cover the mapping and migration in PostgreSQL.

<a name="133-class-diagram"></a>

### 12.3 Class diagram

**Logical class model - candidate-approved boundaries ([D42](#d42)–[D45](#d45)).** This is a design view of the ASP.NET Core backend, not an inventory of implemented classes. It follows [D26](#d26), the approved [ER model](#122-entity-relationship-diagram), and the [use case traceability](#use-case-traceability). Controller/service boundaries are confirmed; exact class and operation names, signatures and endpoints remain implementation details. No additional tables or functional requirements are introduced.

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
| `AuthController`, `AuthService`, `JwtTokenService` | Public sign-in, credential verification using ASP.NET Core PasswordHasher, JWT issuance with one-hour lifetime, current-user identity; protected sign-out at the session boundary. See the confirmed cookie transport and CSRF design in [12.4](#124-data-flow-diagram). | [QA6](#qa6), [QA10](#qa10), [QA34](#qa34), [QA35](#qa35) |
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
- Authenticated identity comes from validated JWT claims; Next.js remains a presentation-only frontend; the browser calls ASP.NET Core directly. See the approved cookie and CSRF flow in [12.4](#124-data-flow-diagram). Authentication middleware, exception handling and logging remain cross-cutting rather than business entities.

**Implementation boundary:** the [balance service](./backend/Leave/LeaveBalanceService.cs) is implemented. The MVP uses separate controllers, one shared request service, a calculator with no database dependencies and direct EF Core access. The helper stages changes on the same scoped context. Only the request service saves and commits a request mutation. The [startup initialiser](./backend/Leave/LeaveBalanceInitialiser.cs) owns its separate per-employee transactions. The authentication classes and DTOs are delivered as described in the [API setup](./docs/API.md#authentication-api) and [issue #8 verification](./docs/evidence/Implementation.md#issue-8-authentication-verification). The shared service now handles [employee create/list/detail/cancel](./docs/API.md#employee-requests-api) and [manager pending review and decisions](./docs/API.md#manager-requests-api). The same service reads [shared decisions](#fr-10). Editing is historical design only ([D63](#d63)).

<a name="134-data-flow-diagram"></a>

### 12.4 Data flow diagram

**Approved logical data flow - candidate confirmed [D46](#d46)–[D49](#d49).** The diagrams describe movement of data, not a state diagram or an API route inventory. They follow the [use case model](#121-use-case-diagram), [ER model](#122-entity-relationship-diagram) and approved [class model](#123-class-diagram). Existing requirements and feature priorities remain unchanged. The transport/security choices below refine [D11](#d11), [D15](#d15)–[D17](#d17) and are confirmed in [D46](#d46)–[D49](#d49).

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

The diagram uses local labels: the data stores above are not decisions from [decision log](#10-decision-log). All stores are logical tables within one PostgreSQL database, not separate services. [P3](#dfd-p3) includes the ASP.NET Core authorisation middleware, controllers, shared request service, pure calculator and balance helper. Optional stores and flows apply only if the corresponding features are delivered. The login and logout transport is detailed below; no password hash, JWT response body or internal database record is returned to browser JavaScript.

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

Implementation reference: [OWASP CSRF prevention guidance](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html). Local authentication transport is implemented; see [#12 evidence](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification) for coverage and limitations.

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

The candidate approved [D46](#d46)–[D49](#d49). [Issue #8 verification](./docs/evidence/Implementation.md#issue-8-authentication-verification) records the checks for authentication, CORS, CSRF, browser transport, and loopback exposure. [Issue #9 verification](./docs/evidence/Implementation.md#issue-9-employee-request-verification) and [#10 evidence](./docs/evidence/Implementation.md#issue-10-manager-endpoint-verification) cover employee and manager APIs. Browser authentication is covered by [#12 evidence](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification). Direct leave UI transport and recovery samples: [#13](./docs/evidence/Implementation.md#issue-13-employee-frontend-verification) and [#14 evidence](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification). See remaining cross-cutting checks under [QA34](#qa34), [QA35](#qa35), [QA42](#qa42) and [QA45](#qa45).

<a name="135-design-deliverables"></a>

### 12.5 Design deliverables

| Diagram | Purpose | Status |
|---|---|---|
| Use case | Actors and user goals. | Reviewed in [12.1](#121-use-case-diagram) |
| ER | Database entities, relationships, keys and integrity constraints. | Approved in [12.2](#122-entity-relationship-diagram) |
| Class | Backend class responsibilities and relationships. | Approved boundaries in [12.3](#123-class-diagram) |
| Data flow | Movement of data between users, frontend, backend API and PostgreSQL. | Approved in [12.4](#124-data-flow-diagram) |

<a name="5-framework-and-technology-choices"></a>

## 13. Framework and technology choices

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

<a name="6-the-journey"></a>

## 14. UI and user journey

The [journey map](#3-journey-map) describes the original needs. The delivered dashboards separate personal leave from shared review. Both support Light, Dark and System appearance ([D61](#d61)).

### Employee

The [employee interface](#try-the-employee-interface) uses focused views within `/employee`. Users see only their own requests, newest first. The API supplies the duration, status and decision data; manager names are not in the employee contract. Switching views or reloading discards unsaved form input.

The status filter applies to the employee’s list. Changing the balance year does not filter that list ([D62](#d62)). The request calendar marks unavailable dates and booked halves. A failed holiday read hides estimates rather than suggesting that every weekday is available ([D55](#d55)).

### Manager

After signing in, the manager lands on the [shared pending review queue](./frontend/src/components/manager-dashboard.tsx), oldest first. Each row identifies the employee by display name and ID and includes the request number. They open request details, review the current version and confirm approval or rejection; rejection requires a non-blank reason. The queue refreshes after a successful decision. If a request has changed, the manager must reload and review the new details before confirming again. Opening **Decision history** fetches all saved decisions. Filter by All, Approved or Rejected, then open a read-only outcome. **Back to history** retains the filter. **Refresh** retries a failed read without repeating a decision. Employee-specific history is a [future idea](#18-future-ideas), not part of this workflow.

### Screens

| Screen | Who | Purpose | Feedback and recovery |
|---|---|---|---|
| Login | Guest (unauthenticated user) | Authenticate and redirect by role | Submitting, invalid credentials, session-expiry explanation |
| Employee dashboard / my requests | Employee | View own requests, select a balance year and start a request | Loading, empty, persistent error, text status, refresh after submission |
| New request | Employee | Submit full-day or half-day Annual or Sick leave | Availability for the requested year, inline validation, submitting, success toast, persistent API errors |
| Request details | Employee | See dates, stored duration, outcome and applicable reason; cancel only while Pending | Loading, error, refresh, confirmation, saved status, return to list |
| Manager dashboard / review queue | Manager | View shared pending requests | Loading, empty, error, refresh after decision |
| Decision details | Manager | Review request, approve or reject | Required rejection reason, confirmation, submitting, conflict/review again, success or persistent error |
| Decision history | Manager | Filter approvals and rejections and read saved details | Loading, empty, error; saved decision metadata |

While a change is being saved, the interface disables repeat submissions. Validation messages identify the affected field. A short notification (toast) confirms success, while errors remain visible and explain what to do next. Retry only when it is safe. If the session expires, the user returns to sign-in with an explanation.

After approval or rejection, the API attempts a [decision email](#fr-13). The manager's confirmation concerns the saved outcome, not email delivery. The employee can always sign back in to check the result.

Approval, rejection and cancellation require confirmation because they are final. Dismissing the dialog leaves the request unchanged. See [QA46](#qa46) and [QA47](#qa47).

<a name="37-verification-plan"></a>

## 15. Verification plan

I planned to check each change in the browser, through the API and against the stored records. A success message alone would not tell me whether the right employee, duration or decision had been saved. The plan calls for dummy data, a record of the revision and environment, and a final regression of the delivered workflow.

Manual QA is mandatory. Automated API tests are a Should-have and supplement the manual checks ([D33](#d33), [D34](#d34)). The [QA record](#19-qa-record) distinguishes the checks I performed from those the agent ran.

### Automated API integration tests

Use xUnit, ASP.NET Core `WebApplicationFactory` and PostgreSQL Testcontainers against a disposable real PostgreSQL database, separate from the normal application database. Use migrations and controlled test fixtures; isolate or reset test state between scenarios. Use controlled dates for boundary tests. Do not substitute an in-memory provider for PostgreSQL-specific concurrency checks. No arbitrary coverage percentage is required; frontend verification remains manual for this assessment.

| Priority | Automated coverage | Related QA |
|---|---|---|
| High | Authentication, role and ownership checks, cookie lifecycle and server-side CSRF checks | [QA4](#qa4), [QA5](#qa5), [QA6](#qa6), [QA10](#qa10), [QA11](#qa11), [QA15](#qa15), [QA34](#qa34), [QA35](#qa35) |
| High | Submission, rejection validation, terminal transitions and competing decisions | [QA1](#qa1), [QA8](#qa8), [QA13](#qa13), [QA29](#qa29) |
| High | Concurrent overlaps, date validation, working-day calculation and business-date boundaries | [QA7](#qa7), [QA16](#qa16), [QA17](#qa17), [QA18](#qa18), [QA36](#qa36), [QA37](#qa37), [QA39](#qa39), [QA40](#qa40) |
| If delivered | Balance reservation/restoration, yearly isolation, holidays, editing and half days | [QA19](#qa19), [QA20](#qa20), [QA21](#qa21), [QA22](#qa22), [QA23](#qa23), [QA24](#qa24), [QA25](#qa25), [QA38](#qa38) |

Record the actual automated command, outcomes and omissions in [QA33](#qa33) and the [setup guide](#tests). Verify exact test package versions and Docker access during initialisation. Automated tests do not satisfy the required browser/API/database manual journey on their own.

### Manual verification and regression

| Layer | Planned checks | Proposed tools |
|---|---|---|
| Frontend | Sign in as each role; submit, approve, reject and revisit saved outcomes; check validation, navigation, feedback, error recovery and accessibility. | Chrome or Edge and browser developer tools |
| API | Exercise valid and invalid calls, authorisation, ownership, validation, terminal transitions and competing operations directly. Use separate cookie jars per role and the required Origin/custom header on unsafe requests; check CORS and CSRF ([QA34](#qa34), [QA35](#qa35)). | Postman, curl or VS Code REST Client |
| Database | Inspect stored requests, decision metadata, any implemented allocations and persistence after a non-destructive restart. | PostgreSQL `psql` |
| Diagnostics and performance | Inspect safe correlated logs; if performance testing is delivered, run the agreed local workload. | Docker Compose logs; k6 and browser developer tools (proposed) |

Record scenario/preconditions, steps/test data, expected and actual results, Pass/Fail/Not tested and evidence in [section 19](#19-qa-record). Use screenshots, sanitised API responses, database observations or reproducible commands; never capture credentials, tokens or real personal data. Document defects, fixes and observed retests in [section 20](#20-defects-fixes-and-retests). Reserve time for final regression, a clean checkout ([QA26](#qa26)) and the handover review ([QA32](#qa32)). Keep mandatory checks ahead of optional work.

<a name="38-changes-to-the-plan"></a>

## 16. Changes to the plan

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
| 2026-12-17 | Removed the standalone state diagram from the design deliverables ([#4](https://github.com/aspyring/leave/issues/4#event-39762720395)); began the [use case model](#121-use-case-diagram). | Candidate requested a smaller diagram set. Lifecycle rules and QA remain unchanged. |
| 2026-12-17 | Clarified the [use case actors](#121-use-case-diagram): Guest signs in; authenticated Employee and Manager sign out and access their permitted workflows. | Make the unauthenticated entry point explicit without adding a database role or changing the agreed scope. |
| 2026-12-17 | Began the [ER model](#122-entity-relationship-diagram) after the use case review. | Derive the proposed schema from the agreed requirements before implementation. |
| 2026-12-17 | Confirmed ER design choices [D37](#d37)–[D41](#d41); drafted the [class diagram](#123-class-diagram). | Resolve schema choices and translate the approved ER model into backend responsibilities before implementation. Class design was pending review at this point. |
| 2026-12-18 | Confirmed class design choices [D42](#d42)–[D45](#d45); drafted the [data flow diagram](#124-data-flow-diagram). | Fix backend responsibility boundaries and review authentication transport before implementation. Data flow diagram (DFD) transport choices remained proposed at this point. |
| 2026-12-18 | Confirmed direct browser-to-API transport, API-owned JWT cookie, CSRF checks and loopback port exposure ([D46](#d46)–[D49](#d49)); concluded system design. | Preserve separate frontend and backend without a forwarding layer; keep PostgreSQL private and make direct API QA reproducible. |
| 2026-12-18 | Clarified [#10](./docs/API.md#manager-requests-api) and [#16](https://github.com/aspyring/leave/issues/16) delivery order without changing [D1](#d1)–[D49](#d49). | Persist mandatory decision fields now; verify the deciding manager and time on the outcome view separately. Pending detail does not introduce [FR-10](#fr-10) history. |
| 2026-12-19 | The candidate approved [#17](https://github.com/aspyring/leave/issues/17) with fixed years and explicit reconciliation rules ([D50](#d50), [D51](#d51), [D52](#d52)). | Initialisation and all request writers changed together so that no newly initialised balance could be bypassed by an old workflow. |
| 2026-12-21 | The candidate checked the notices and approved [#43](https://github.com/aspyring/leave/issues/43), including [D53](#d53)–[D56](#d56). | The [implementation and checks](./docs/evidence/Extensions.md#public-holiday-verification) keep historical charges separate from new calculations. |
| 2026-12-21 | The candidate approved [#39](https://github.com/aspyring/leave/issues/39) after [#43](https://github.com/aspyring/leave/issues/43), ahead of editing. | [Half days](./docs/evidence/Extensions.md#half-day-verification) reuse existing periods, balances and calendar checks. Editing remains separate under [FR-11](#fr-11). |
| 2026-12-21 | The candidate promoted [IDEA-01](#idea-01) to [FR-13](#fr-13) and approved implementing [#26](https://github.com/aspyring/leave/issues/26) before [#19](https://github.com/aspyring/leave/issues/19). | The notification trigger uses the existing manager workflow. The original feedback and keyboard acceptance criteria remain open for frontend refinement; focused decision checks do not close that issue. |
| 2026-12-21 | The candidate approved [#47](https://github.com/aspyring/leave/issues/47) before [#19](https://github.com/aspyring/leave/issues/19). | Replace the temporary receipt with [shared history](#d60). The wider interface review remains open. |
| 2026-12-22 | I approved [#19](https://github.com/aspyring/leave/issues/19), including the Zinc and Indigo redesign, three theme preferences and employee status filtering. I dropped [FR-11](#fr-11). | Prioritise clarity, keyboard access and regression evidence over editing. See [D61](#d61), [D62](#d62) and [D63](#d63). |

**Issue [#9](https://github.com/aspyring/leave/issues/9) scope clarification (2026-12-18):** [#9](https://github.com/aspyring/leave/issues/9) implements authoritative backend weekday counts ([FR-07](#fr-07), [R6](#r6)), because the request is stored with its duration. [#18](https://github.com/aspyring/leave/issues/18) retains frontend calculation, API/UI consistency and full [QA18](#qa18).

<a name="8-task-tracking-and-evidence"></a>

## 17. Task tracking and evidence

**Tracker:** [Leave Management System](https://github.com/users/aspyring/projects/2) (access may be restricted). [Issue list](https://github.com/aspyring/leave/issues?q=is%3Aissue).

The table follows the original dependencies, not issue number order or a claim that every check passed. The board tracks work from Planned through In progress to Done. The [Definition of Done](#11-definition-of-done) applies to each task.

| Task | Depends on | Outcome and completion check |
|---|---|---|
| [#3](https://github.com/aspyring/leave/issues/3) | None | Agree the [plan](#3-journey-map) before feature work. |
| [#4](https://github.com/aspyring/leave/issues/4), [#5](https://github.com/aspyring/leave/issues/5) | [#3](https://github.com/aspyring/leave/issues/3) | Review the [four design views](#12-system-design) and capture the [planning board](#dated-evidence). |
| [#6](https://github.com/aspyring/leave/issues/6) | [#5](https://github.com/aspyring/leave/issues/5) | Start the [local stack](./docs/evidence/Setup.md#infrastructure-verification) and verify service isolation. |
| [#7](https://github.com/aspyring/leave/issues/7) | [#6](https://github.com/aspyring/leave/issues/6), [#4](https://github.com/aspyring/leave/issues/4) | Migrate and [seed twice](./docs/evidence/Implementation.md#issue-7-database-verification) without losing data. |
| [#8](https://github.com/aspyring/leave/issues/8) | [#7](https://github.com/aspyring/leave/issues/7) | Check [sign-in, expiry and role restrictions](./docs/evidence/Implementation.md#issue-8-authentication-verification). |
| [#9](https://github.com/aspyring/leave/issues/9) | [#8](https://github.com/aspyring/leave/issues/8) | Create and read [owner-scoped requests](./docs/evidence/Implementation.md#issue-9-employee-request-verification). |
| [#10](https://github.com/aspyring/leave/issues/10) | [#9](https://github.com/aspyring/leave/issues/9) | Decide a Pending request once and [reject invalid actions](./docs/evidence/Implementation.md#issue-10-manager-endpoint-verification). |
| [#11](https://github.com/aspyring/leave/issues/11) | [#10](https://github.com/aspyring/leave/issues/10) | Validate, self-review and merge a [pull request](#pull-request). Explicit self-review evidence is missing. |
| [#12](https://github.com/aspyring/leave/issues/12) | [#8](https://github.com/aspyring/leave/issues/8), [#6](https://github.com/aspyring/leave/issues/6) | Redirect guests and restore the [correct dashboard](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification). |
| [#13](https://github.com/aspyring/leave/issues/13) | [#9](https://github.com/aspyring/leave/issues/9), [#12](https://github.com/aspyring/leave/issues/12) | Submit and [retrieve the saved outcome](./docs/evidence/Implementation.md#issue-13-employee-frontend-verification) after sign-in. |
| [#14](https://github.com/aspyring/leave/issues/14) | [#10](https://github.com/aspyring/leave/issues/10), [#12](https://github.com/aspyring/leave/issues/12) | Complete [both manager decisions](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification) in the browser. |
| [#15](https://github.com/aspyring/leave/issues/15) | [#9](https://github.com/aspyring/leave/issues/9), [#13](https://github.com/aspyring/leave/issues/13) | [Cancel](./docs/evidence/Implementation.md#issue-15-cancellation-verification) only the owner’s Pending request. |
| [#16](https://github.com/aspyring/leave/issues/16) | [#10](https://github.com/aspyring/leave/issues/10), [#13](https://github.com/aspyring/leave/issues/13) | Show the saved [manager ID and time](./docs/evidence/Implementation.md#issue-16-decision-metadata-verification) to both roles. |
| [#18](https://github.com/aspyring/leave/issues/18) | [#9](https://github.com/aspyring/leave/issues/9) | Compare the [Friday–Monday preview and saved duration](./docs/evidence/Implementation.md#issue-18-working-day-consistency). |
| [#17](https://github.com/aspyring/leave/issues/17) | [#9](https://github.com/aspyring/leave/issues/9), [#13](https://github.com/aspyring/leave/issues/13) | Prevent overspending and [reconcile balances](./docs/evidence/Extensions.md#leave-balance-verification). |
| [#19](https://github.com/aspyring/leave/issues/19) | [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14), [#15](https://github.com/aspyring/leave/issues/15), [#16](https://github.com/aspyring/leave/issues/16), [#17](https://github.com/aspyring/leave/issues/17), [#18](https://github.com/aspyring/leave/issues/18) | Check [validation, feedback and keyboard access](./docs/evidence/Accessibility.md#frontend-accessibility-verification). |
| [#20](https://github.com/aspyring/leave/issues/20) | [#19](https://github.com/aspyring/leave/issues/19) | Record all [55 scenario outcomes](#qa20-final), including exclusions. |
| [#21](https://github.com/aspyring/leave/issues/21) | [#20](https://github.com/aspyring/leave/issues/20) | Reconcile [defects and retests](#20-defects-fixes-and-retests). |
| [#22](https://github.com/aspyring/leave/issues/22) | [#19](https://github.com/aspyring/leave/issues/19) | Compare the [report and design](#12-system-design) with the implementation. |
| [#23](https://github.com/aspyring/leave/issues/23) | [#22](https://github.com/aspyring/leave/issues/22) | Distinguish [logged time, estimates and AI contributions](#22-effort-and-ai-record). |
| [#24](https://github.com/aspyring/leave/issues/24) | [#21](https://github.com/aspyring/leave/issues/21), [#22](https://github.com/aspyring/leave/issues/22) | Verify [unaided setup](#qa26) and record omissions. |
| [#25](https://github.com/aspyring/leave/issues/25) | [#24](https://github.com/aspyring/leave/issues/24), [#23](https://github.com/aspyring/leave/issues/23) | Capture the final board and [record submission](#submission-readiness). |

### Dated evidence

| Date | What it shows | Link |
|---|---|---|
| Committed 2026-12-18 | Planning state ([#4](https://github.com/aspyring/leave/issues/4) in progress, [#6](https://github.com/aspyring/leave/issues/6) still Todo); capture date not established | [Board image](./docs/evidence/github-projects-board.jpg) |
| 2026-12-18 | Implementation progress (not a board screenshot) | [Manager API merge](https://github.com/aspyring/leave/pull/30), [browser evidence](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification) |
| Pending | Final board snapshot | [#25](https://github.com/aspyring/leave/issues/25) |

The [initial commit](https://github.com/aspyring/leave/commit/eae992e) preceded the [local stack](https://github.com/aspyring/leave/commit/f522e86). The database work separated [schema](https://github.com/aspyring/leave/commit/4cd3849), [startup and seeding](https://github.com/aspyring/leave/commit/f2441cb) and [persistence evidence](https://github.com/aspyring/leave/commit/54d7c42).

### Pull request

| PR | What changed | Validation evidence |
|---|---|---|
| [#27](https://github.com/aspyring/leave/pull/27) | Schema and seed, merged [25077d8](https://github.com/aspyring/leave/commit/25077d8) | PR links [database checks](./docs/evidence/Implementation.md#issue-7-database-verification). |
| [#28](https://github.com/aspyring/leave/pull/28) | Authentication, merged [c1fc432](https://github.com/aspyring/leave/commit/c1fc432) | PR reports 42 tests; [original results](./docs/evidence/Implementation.md#issue-8-authentication-verification). |

| Issues | Merged pull requests, in the same order |
|---|---|
| [#7](https://github.com/aspyring/leave/issues/7), [#8](https://github.com/aspyring/leave/issues/8), [#9](https://github.com/aspyring/leave/issues/9), [#10](https://github.com/aspyring/leave/issues/10) | [#27](https://github.com/aspyring/leave/pull/27), [#28](https://github.com/aspyring/leave/pull/28), [#29](https://github.com/aspyring/leave/pull/29), [#30](https://github.com/aspyring/leave/pull/30) |
| [#12](https://github.com/aspyring/leave/issues/12), [#13](https://github.com/aspyring/leave/issues/13), [#14](https://github.com/aspyring/leave/issues/14), [#15](https://github.com/aspyring/leave/issues/15), [#16](https://github.com/aspyring/leave/issues/16) | [#31](https://github.com/aspyring/leave/pull/31), [#32](https://github.com/aspyring/leave/pull/32), [#33](https://github.com/aspyring/leave/pull/33), [#34](https://github.com/aspyring/leave/pull/34), [#35](https://github.com/aspyring/leave/pull/35) |
| [#18](https://github.com/aspyring/leave/issues/18) | [#36](https://github.com/aspyring/leave/pull/36) |

Issue [#11](https://github.com/aspyring/leave/issues/11) is closed and cites [#28](https://github.com/aspyring/leave/pull/28), [#27](https://github.com/aspyring/leave/pull/27). Both pull requests were described, validated and merged, but no explicit self-review record was found in merged PR descriptions, comments or reviews. Candidate confirmation is still needed.

### Subsequent delivery

| Date (2026) | Issues and results | Merged pull requests |
|---|---|---|
| 18–19 Dec | [Mandatory regression](./docs/evidence/MVP.md#mandatory-mvp-regression), report review and [#17](https://github.com/aspyring/leave/issues/17) balances. | [#37](https://github.com/aspyring/leave/pull/37), [#38](https://github.com/aspyring/leave/pull/38), [#40](https://github.com/aspyring/leave/pull/40) |
| 20 Dec | [#41](https://github.com/aspyring/leave/issues/41) source documentation. | [#42](https://github.com/aspyring/leave/pull/42) |
| 21 Dec | [#43](https://github.com/aspyring/leave/issues/43) added verified holidays before [#39](https://github.com/aspyring/leave/issues/39) applied half-day charging. | [#44](https://github.com/aspyring/leave/pull/44), [#45](https://github.com/aspyring/leave/pull/45) |
| 21 Dec | [#26](https://github.com/aspyring/leave/issues/26) added local capture and [#47](https://github.com/aspyring/leave/issues/47) added shared history before the redesign. The [approved sequence](#16-changes-to-the-plan) differed from the original dependency on [#19](https://github.com/aspyring/leave/issues/19) for notifications. | [#46](https://github.com/aspyring/leave/pull/46), [#49](https://github.com/aspyring/leave/pull/49) |
| 22 Dec | [#19](https://github.com/aspyring/leave/issues/19) delivered the redesign. [#20](https://github.com/aspyring/leave/issues/20) included the [role-switch correction](https://github.com/aspyring/leave/commit/ed040bd) and [regression](#qa20-final). The [clock log](https://github.com/aspyring/leave/commit/9561e12) followed. | [#50](https://github.com/aspyring/leave/pull/50), [#51](https://github.com/aspyring/leave/pull/51), [#52](https://github.com/aspyring/leave/pull/52) |

**22 December 2026 update.** The issue list now shows [#20](https://github.com/aspyring/leave/issues/20) and [#24](https://github.com/aspyring/leave/issues/24) closed. Closure does not supply a new unaided setup record or change the [evidence gaps](#q20-handover). [Candidate checks](#candidate-performed-manual-qa) are separate from pull request self-review.

<a name="future-ideas"></a>

## 18. Future ideas

The following ideas were originally outside the committed assessment scope. The plan was to track each idea in the project backlog as a separate GitHub issue labelled `idea` and `not-implemented`. Only [IDEA-01](#idea-01) was found in the issue list on 2026-12-18.

| ID | Idea / outcome | Dependencies | Status / issue |
|---|---|---|---|
| <a name="idea-01"></a>IDEA-01 | Notify employees by email when a decision is made. | [FR-04](#fr-04), [FR-05](#fr-05) | Originally not implemented. Promoted on 21 December 2026 and [verified locally](./docs/evidence/Extensions.md#decision-email-verification) as [FR-13](#fr-13); [#26](https://github.com/aspyring/leave/issues/26) |
| <a name="idea-02"></a>IDEA-02 | Allow a manager to select an employee and view that employee's leave request history. Search and filters by status, type or year are optional proposals, not confirmed requirements. | [FR-01](#fr-01), [FR-04](#fr-04), [FR-10](#fr-10), [NFR-04](#nfr-04) | Not implemented; issue link pending |

For [IDEA-02](#idea-02), a future completion check is that an authorised manager sees only the selected employee's correct history and unauthorised callers cannot access it. Keep the feature deferred unless explicitly brought into scope.

<a name="9-qa-record"></a>

## 19. QA record

<a name="qa20-final"></a>
### Final regression — 22 December 2026

**52 Pass, 2 Fail and 1 Not Tested across 55 scenarios.** The two failures are evidence gaps in [delivery](#qa31) and [handover](#qa32), not broken leave workflows. The [pending edit](#qa23) was excluded under [D63](#d63). [QA24](#qa24) counts only the stale-decision check as a pass; its editing cases are **Not Tested**. No application failure remained open after the [role-switch retest](#b28).

For [#20](https://github.com/aspyring/leave/issues/20), the agent started at [`92a1157`](https://github.com/aspyring/leave/commit/92a1157ffef8c7012342ab605ce53acbf7cb8efa), the merge of [#50](https://github.com/aspyring/leave/pull/50) closing [#19](https://github.com/aspyring/leave/issues/19). The final application source corresponds to local revision `ed040bd`. The dated entry in each row is the current assessment. Earlier observations remain for comparison; their references to deferred features describe the build at that time. Browser automation, direct HTTP requests, independent SQL and mailbox reads below were agent work, not [candidate sign-off](#candidate-performed-manual-qa).

[Build](#q20-build) · [Browser](#q20-journeys) · [API](#q20-api) · [Database](#q20-persist) · [Concurrency](#q20-races) · [Mail](#q20-mail) · [Performance](#q20-performance) · [Scope](#q20-scope) · [Handover](#q20-handover)

<a name="q20-build"></a>
#### Builds and automated regression

Both baseline and corrected revisions passed the [build and test sequence](#tests). Release builds with `-p:GenerateDocumentationFile=true` produced no warnings or errors. The generated XML contained 319 API and 263 test members. EF reported no model drift.

| Check | Result on each revision |
|---|---|
| Backend Release tests | 248 passed, 0 failed, 0 skipped. |
| Frontend tests | 43 passed, 0 failed, 0 skipped. |
| Lint, type check, production build and both Compose builds | All passed. The clean install (`npm ci --no-audit`, 552 packages) warned about deprecated ESLint 9.39.5. Node also warned about module detection when importing the TypeScript fixture. |

The agent traced [browser requests](./frontend/src/lib/api.ts) directly to the API, not through Next.js. [Request processing](./backend/Leave/LeaveRequestService.cs) owns saving and committing. The [balance helper](./backend/Leave/LeaveBalanceService.cs) shares the scoped context. The [manager controller](./backend/Controllers/ManagerLeaveController.cs) only calls notification after a successful return and transaction disposal. This supports [D42](#d42)–[D46](#d46) and [D58](#d58); the [lock test](#q20-races) checks the runtime boundary.

<a name="q20-journeys"></a>
#### Browser journeys and role changes

For the mutating run, use the [isolated browser procedure](./docs/evidence/qa20/Reproduction.md#browser-runs) before the [accessibility regression](./docs/evidence/Accessibility.md#running-the-accessibility-regression).

Both uninterrupted journeys completed. The browser saved `#1`–`#6`, warned about excess Sick leave, prevented an overlapping range, accepted opposite periods, and handled cancellation before a stale approval. The provisional March holiday reduced the preview to two days. An intercepted late 401 did not replace the new form. Aborting submission sent just one attempt despite repeated Enter. Dropping the committed response for `#6` showed uncertainty, not success; the manager and owner then read Rejected. Repeated holiday and availability reads recovered on request. Injection tests are not evidence of service outages.

Additional Chromium checks used fresh sign-ins, real wrong credentials and direct route visits. The [owner list](./docs/evidence/qa20/owner.png) retained 2027 while Pending, Approved, Rejected and Cancelled isolated `#4`, `#1`, `#2` and `#3` respectively. All restored the four rows. The manager retained Rejected on refresh and return from read-only details. The [original 70-row audit](./docs/evidence/Accessibility.md#final-frontend-coverage-audit) supplies historical evidence for other permutations, including real 200% zoom. The role-switch fix changed session revalidation, not layout, filters, zoom or theme controls. The earlier audit was not counted as 70 new tests.

After the [persistence checkpoint](#q20-persist), interrupted cancellation and rejection on `#14` followed by failed reads hid unsafe actions until refresh. A blank reason returned focus to the field. The unsent draft survived the failed rejection. The browser then lost the successful responses to submission and cancellation of `#15`. It reported uncertainty and recovered the saved Cancelled state, without a second write. A competing submission for `#16` made the displayed availability stale. The form reported the 409 overlap. The manager then saw approval success alongside a failed queue refresh. The owner's losing cancellation showed Approved with no new cancel action.

The corrected run completed 48 axe scans with zero reported violations and 288 width checks (320, 390, 768, 1,024, 1,280 and 1,440 CSS pixels). Checks covered System changes, saved Light and Dark choices, tab order, focus after retry and dismissal, error association, contrast, explicit calendar dismissal and long text. Targeted activation is not proof of Tab order. Firefox, Safari, physical touch devices and screen readers were not exercised: the retained harness targets Chromium and emulates touch. This limits [NFR-06](#nfr-06) evidence to the selected criteria.

In a headed, shared-profile test, the first tab missed sign-out while the second switched to manager. Before the fix its next session check returned 200 and opened the manager queue. After the fix the same check returned 200 but the old tab [showed sign-in](./docs/evidence/qa20/role-change.png). Chromium reported the first page as visible even with the other tab in front, so this probe relied on periodic revalidation. The retained test separately dispatches a visibility event and checks that the manager can refresh. Same-role replacement discards previous user data. This is a local display safeguard, not token revocation: a full reload can restore the shared account. See [K3.8](#k3-8).

<a name="q20-api"></a>
#### Direct HTTP checks and diagnostics

With the six browser records still in place, the agent used separate HTTP clients for a guest, two employees and a manager. [65 redacted observations](./docs/evidence/qa20/api.txt) comprise six 200s, three 204s, nineteen 400s, six 401s, nineteen 403s, two 404s, one 405 and nine 409s. The unsupported HEAD had no business effect. Responses used `no-store`; error media types were `application/problem+json`. Both preflights returned 204 but only the exact frontend origin was granted credentialed access. Missing or incorrect headers and missing, null or mismatched origins returned 403 for login, submission and logout. The legitimate session survived denied logout. Valid logout returned 204 and the following read returned 401.

The agent checked missing and malformed input, owner, duration, status and version injection, invalid periods, reversed dates, calendar boundaries, insufficient leave, non-owners, wrong roles, final states and a stale version. Comparing five ordered table digests and three message IDs and bodies before and after this group found no change. The [browser security tests](./backend.tests/BrowserSecurityTests.cs) also cover unsafe routes. [JWT tests](./backend.tests/JwtBoundaryTests.cs) checked expiry at exactly one hour and rejected token substitution. The local cookie was host-only, HttpOnly, SameSite=Lax and scoped to `/api`; the [HTTPS test host](./backend.tests/ProductionTransportTests.cs) is separate from local HTTP.

On the corrected build the agent compared the cookie value in memory with four successful API response bodies, visited URLs, visible text, document cookies and both browser storage areas. It was absent. Reload retained access. Clearing the cookie and triggering revalidation produced a real 401, sign-in and no dashboard. Chromium also received 403 on a logout without the CSRF header and blocked the attempt from the alternate loopback hostname. The session survived both, but not valid sign-out.

**Natural expiry, original application `92a1157`.** The agent signed in as Employee 1 in a separate Chromium context at 10:25:01 Mauritius time. The clock was not overridden, no cookie was removed and the page stayed open. The initial cookie had about 3,599.31 seconds left. At 11:25:01, after **3,599.728 seconds** of observation, `GET /api/auth/me` returned 401. The dashboard was absent and the sign-in page explained that the session was no longer valid. This closes the gap in the [earlier browser audit](./docs/evidence/Accessibility.md#final-frontend-coverage-audit). It measures the visible check, not the exact instant of server rejection. The corrected build repeated the controlled boundary and cleared-cookie checks, not a second hour-long wait.

Before the persistence exercise the corrected backend logged 14 submissions, 26 validation refusals, 15 conflicts, two rejected logins, eight SMTP acceptances and two delivery timeouts. Searches for the isolated credentials, token and header markers and synthetic rejection text found no matches. The [controlled error test](./backend.tests/SafeErrorTests.cs) verified a sanitised 500 and matching trace ID in the test host, not a deliberately broken live service. The [original startup diagnostics](./docs/evidence/MVP.md#diagnostics-and-time-boundaries) and [seed-conflict tests](./backend.tests/PublicHolidaySchemaTests.cs) cover other failure paths. The example configuration is tracked; the local environment file is ignored. Three distinct stored password verifiers were observed without exporting them.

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

The [reproduction procedure](./docs/evidence/qa20/Reproduction.md#performance-fixture-and-timing) uses a fresh 1,000-request fixture, eight employees and two managers. After a 60-second warm-up, 20 paced rounds ran over ten minutes. Times below are in milliseconds. Page readiness includes the populated view, not just the first paint.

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

At the 22 December [tracker review](https://github.com/users/aspyring/projects/2): 28 items, 22 Done, [#20](https://github.com/aspyring/leave/issues/20) In Progress and five Todo. The [initial image](#dated-evidence) lacks a confirmed capture date. The merged PRs include validation, but no explicit candidate self-review was found in the 19 descriptions, reviews or comments inspected. The live board is not a dated final snapshot. [QA31](#qa31) therefore fails the full traceability criterion.

[QA32](#qa32) fails the full readiness review: [defect reconciliation](https://github.com/aspyring/leave/issues/21), [final diagrams and README](https://github.com/aspyring/leave/issues/22), [candidate manual QA and AI record](https://github.com/aspyring/leave/issues/23), [unaided clean checkout](https://github.com/aspyring/leave/issues/24) and [submission evidence](https://github.com/aspyring/leave/issues/25) remain separate. The earlier clean-clone check was not repeated as a final submission exercise. The candidate has supplied [clock entries](./docs/evidence/log.csv) totalling 1,404.5 minutes (23 hours 24.5 minutes) across 17–21 December, with an estimated allocation to the effort phases below. This does not imply candidate manual review or completion of unexecuted work.

**Remaining candidate checks.** These are suggested manual checks on disposable data, not additional claims of work completed.

1. In separate employee and manager profiles, submit a full day and two complementary halves. Compare the reservations with the owner's list and the manager's queue. Approve, reject with a reason and cancel different requests. Compare the owner's details and balances with the API and [stored charges](./docs/evidence/qa20/check.sql).
2. Check that a second employee cannot access those requests. Leave one review open while the owner cancels. Confirm that the stale action requires a fresh review. Repeat the [role switch](#qa48) on this fix and check sign-out and expiry.
3. Navigate both roles by keyboard at desktop and tablet widths. Check visible focus, calendar dismissal, validation, status text and the Light, Dark and System choices.
4. Record the revision, observations, actual time and any discrepancy. Keep [completed candidate observations](#candidate-performed-manual-qa) distinct from this checklist and the [agent's runs](#qa20-final).

#### How to read the scenario register

Each row gives the procedure, expected outcome, observation and evidence. **Pass** means the observed behaviour matched the expectation; **Fail** means it did not. **Not Tested** means the check was not executed. Earlier **Partial** results retain their original scope. A pass does not cover deferred sub-checks.

The [test suite](./docs/evidence/MVP.md#automated-regression-tests), [browser automation](./docs/evidence/MVP.md#browser-automation), [direct API and SQL checks](./docs/evidence/MVP.md#direct-api-and-database-checks) and [diagnostics](./docs/evidence/MVP.md#diagnostics-and-time-boundaries) are agent evidence. Only [candidate checks](#candidate-performed-manual-qa) indicate personal verification. Numbers such as `#1` denote test records, not issues.

[Submission and access](#submission-decisions-and-access) · [Persistence and rules](#persistence-identity-and-leave-rules) · [Optional features](#balances-holidays-edits-and-half-days) · [Setup and delivery](#setup-concurrency-and-delivery-evidence) · [Security and dates](#session-security-dates-and-consistency) · [Build and usability](#build-design-and-user-experience)

### Submission, decisions and access

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa1"></a>QA1 · **Pass**<br>Employee submits a valid request | Sign in as Employee 1 and submit a valid future request.<br>**Expected:** The request is saved as Pending and appears in the employee’s list. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: the first employee saved Morning `#1` and full days `#2`–`#4` as Pending. The list and the reservations agreed.<br><br>**Earlier (Pass):** Employee 1 saved Annual `#1` and Sick `#2`. Both appeared as Pending.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa2"></a>QA2 · **Pass**<br>Manager approves a pending request | Sign in as manager; approve the request; sign out and sign in as its owner.<br>**Expected:** The decision is saved as Approved and remains visible to the owner after signing in again. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: `#1` remained Approved after a fresh sign-in. The original 0.5 charge was not taken twice.<br><br>**Earlier (Pass):** After signing back in, the owner saw Approved for `#1`. The manager ID (3) and local decision time matched the database.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa3"></a>QA3 · **Pass**<br>Manager rejects a pending request | Reject a second pending request with a reason; sign in as its owner.<br>**Expected:** The Rejected status and reason are saved and visible to the employee. | [22 Dec · Browser](#q20-journeys): Browser and SQL: `#2` was Rejected. Its owner saw the complete trimmed 1,215-character reason after signing in again.<br><br>**Earlier (Pass):** After signing back in, the owner saw Rejected for `#2`. The trimmed reason matched the database.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa4"></a>QA4 · **Pass**<br>Employee tries to approve or reject (direct API call) | Call the decision endpoint with an employee session cookie and valid CSRF Origin/header.<br>**Expected:** The API refuses access and leaves the status unchanged. | [22 Dec · HTTP](#q20-api): Direct API: employee approval and rejection both returned 403. Request `#4` remained Pending.<br><br>**Earlier (Pass):** The API returned 403 for both approval and rejection attempts by an employee.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa5"></a>QA5 · **Pass**<br>Employee reads another employee's request (direct API call) | Use Employee 2 session cookie to retrieve Employee 1 request.<br>**Expected:** The API returns Forbidden or Not Found without disclosing any request data. | [22 Dec · HTTP](#q20-api): Direct API: Employee 2 received 404 when reading or cancelling `#4`. Neither response disclosed it.<br><br>**Earlier (Pass):** Employee 2 initially saw an empty list. The API returned 404 for Employee 1’s request.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa6"></a>QA6 · **Pass**<br>Call a protected endpoint without signing in | Open a protected browser route and call a protected API endpoint without a session or token.<br>**Expected:** Browser returns to login without exposing protected data; API returns 401 (authentication required). | [22 Dec · HTTP](#q20-api): Browser and API: guests reached sign-in on both routes. Anonymous employee, queue and history reads returned 401.<br><br>**Earlier (Pass):** Both dashboards redirected guests to login. Anonymous API reads returned 401.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa7"></a>QA7 · **Pass**<br>Invalid input (end before start, missing fields) | Submit missing fields and an end date before the start date.<br>**Expected:** The UI explains the problem and the API rejects the submission. | [22 Dec · HTTP](#q20-api): Browser and API: blank submission focused type. The picker normalises reversed clicks; missing fields and reversed JSON bounds returned 400.<br><br>**Earlier (Pass):** The form identified missing fields and reversed dates. The API returned 400 in both cases.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa8"></a>QA8 · **Pass**<br>Decide a request that is already decided | Attempt a second decision on an approved or rejected request.<br>**Expected:** The second decision is blocked and the status remains unchanged. | [22 Dec · HTTP](#q20-api): API and SQL: repeating terminal actions returned 409. Versions, balances and message counts did not change.<br><br>**Earlier (Pass):** A second approval of `#9` returned 409. The automated tests for final states passed.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |

### Persistence, identity and leave rules

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa9"></a>QA9 · **Pass**<br>Restart containers without deleting volumes | Run `docker compose down` and then `docker compose up` without deleting volumes. Compare the records before and after.<br>**Expected:** The users and requests are still present. | [22 Dec · Records](#q20-persist): SQL, Mailpit and browser: all three recovery operations preserved the records. Both roles could read them after recreation.<br><br>**Earlier (Pass):** **Agent:** Full-row checksums matched for all seven requests, users and leave types before and after restarting with the same volume. **Candidate:** Requests and decision details were unchanged after restart and recreation. Both roles still worked and the pending queue remained correct.<br>[Agent MVP regression](./docs/evidence/MVP.md#mandatory-mvp-regression); [candidate persistence check](#candidate-manual-qa--data-persistence)<br>[Later balance checks](./docs/evidence/Extensions.md#leave-balance-verification) |
| <a name="qa10"></a>QA10 · **Pass**<br>Authentication | With no existing session, open the login page and submit valid credentials for each seeded role; sign out between attempts. Try incorrect credentials and call a protected endpoint with invalid or expired JWT cookies.<br>**Expected:** Login is available to guests; valid credentials establish the correct role and dashboard; incorrect credentials leave the user unauthenticated; invalid or expired tokens do not grant protected access. | [22 Dec · Browser](#q20-journeys): Browser and tests: a wrong password gave generic feedback. Both employees and the manager signed in. Invalid and expired cookies were denied.<br><br>**Earlier (Pass):** The agent checked guest access, incorrect credentials, both roles and sign-out. Tests with invalid and expired JWTs passed.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa11"></a>QA11 · **Pass**<br>Manager submits leave | Call the employee submission endpoint with a manager session cookie and valid CSRF Origin/header.<br>**Expected:** Access is denied; no request is stored. | [22 Dec · HTTP](#q20-api): Direct API and SQL: manager submission returned 403. No row was added.<br><br>**Earlier (Pass):** The manager’s POST returned 403 despite valid security headers. No request was created.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa12"></a>QA12 · **Pass**<br>Manager queue and history | Create requests as both employees; review as manager; decide one.<br>**Expected:** Both pending requests are visible; the decided request leaves the queue and, if history is delivered, appears there. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: the queue returned `#4` then `#5`. History returned `#6`, `#2`, `#1`. Outcome filters showed one approval and two rejections.<br><br>**Earlier (Pass):** The manager saw `#7` and `#8` from different employees. Approving `#8` left only `#7`. History was deferred.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression). 21 December: [#47](https://github.com/aspyring/leave/issues/47) completed the [history checks](./docs/evidence/Extensions.md#manager-history-verification). |
| <a name="qa13"></a>QA13 · **Pass**<br>Rejection reason | Attempt rejection with missing, empty and whitespace-only reasons.<br>**Expected:** API rejects each attempt; request remains Pending. | [22 Dec · HTTP](#q20-api): Browser and API: blank feedback returned focus to the reason. Missing, empty and whitespace-only reasons returned 400 without changing `#4`.<br><br>**Earlier (Pass):** Missing, empty and whitespace-only reasons returned 400. The UI also blocked whitespace. The automated tests checked that the request remained Pending.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa14"></a>QA14 · **Pass**<br>Decision metadata | Approve and reject separate requests; inspect persisted data.<br>**Expected:** Correct manager identity and timestamp are stored for each decision. | [22 Dec · Records](#q20-persist): Browser and SQL: manager 3 decided `#1` at 06:44 UTC and `#5` at 06:47 UTC. The views showed 10:44 and 10:47 in Mauritius.<br><br>**Earlier (Pass):** The stored manager ID (3), UTC times and reasons matched both outcomes in the browser.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa15"></a>QA15 · **Pass**<br>Cancellation and ownership | Cancel own pending request; attempt cancellation by another employee and after a decision.<br>**Expected:** Only the owner of a pending request succeeds; terminal state remains unchanged. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: the owner cancelled `#3`. Foreign cancellation returned 404 and terminal attempts returned 409.<br><br>**Earlier (Pass):** The owner cancelled `#3`. Cancelling another employee’s request returned 404. Cancelling an Approved request returned 409. Tests confirmed that final states could not be changed.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa16"></a>QA16 · **Pass**<br>Past dates | Submit a request starting before the current application date.<br>**Expected:** Request is rejected without persistence. | [22 Dec · HTTP](#q20-api): Browser and API: yesterday was disabled. A 21 December start returned 400 on 22 December. No reservation was made.<br><br>**Earlier (Pass):** The form blocked the past date. The API returned 400 without adding a row.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa17"></a>QA17 · **Pass**<br>Overlaps | Submit overlapping pending and approved requests, including Friday–Sunday followed by Sunday–Monday (use working Friday and Monday); repeat against rejected/cancelled requests. See [QA25](#qa25) for half-day exceptions.<br>**Expected:** Active inclusive calendar-range overlaps are blocked even when only Sunday intersects; terminal rejected/cancelled requests do not block valid submissions. | [22 Dec · HTTP](#q20-api): API and tests: Approved `#1` and Pending `#4` blocked overlaps. A shared Sunday with `#14` returned 409. The dates of `#3` and `#11` were reusable.<br><br>**Earlier (Pass):** The browser blocked active overlaps and allowed reuse of cancelled dates. Automated tests covered a shared Sunday and both active and both inactive states. Half days were not tested.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa18"></a>QA18 · **Pass**<br>Weekend calculation | Submit a Friday–Monday range without weekday holidays.<br>**Expected:** Two working days are calculated consistently by API and UI. | [22 Dec · Records](#q20-persist): API, browser and SQL: `#10` saved 5–8 March as two days. The earlier browser preview remains in the [weekend check](./docs/evidence/Implementation.md#issue-18-working-day-consistency).<br><br>**Earlier (Pass):** For Annual leave on 5–8 March 2027, the preview, saved views, API and database all showed two days.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |

### Balances, holidays, edits and half days

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa19"></a>QA19 · **Pass**<br>Balance lifecycle | Inspect both seeded balances; submit, approve, reject and cancel separate requests; exceed available balance.<br>**Expected:** Correct type is reserved; approval does not deduct again; rejection/cancellation restores once; excess is rejected. | [22 Dec · Records](#q20-persist): Browser, API, SQL and tests: both categories reserved on submission. Approval retained the charge; rejection and cancellation restored it. Exact spend passed and excess returned 400.<br><br>**Earlier (Pass):** The agent verified both leave types, exact and excessive submissions and one-time restoration. [Balance evidence](./docs/evidence/Extensions.md#leave-balance-verification).<br>**Earlier MVP:** [FR-08](#fr-08) was deferred. No balance was available to test ([#17](https://github.com/aspyring/leave/issues/17)).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa20"></a>QA20 · **Pass**<br>Concurrent balance changes | Submit competing requests whose total exceeds the remaining balance; repeat restoration attempt.<br>**Expected:** No overspending or duplicate restoration; persisted balance is consistent. | [22 Dec · Tests](#q20-races): PostgreSQL tests: competing requests could not spend the last two days twice. Competing releases returned the original half once.<br><br>**Earlier (Pass):** The agent verified competing reservations and restoration in both lock orders. [Balance evidence](./docs/evidence/Extensions.md#leave-balance-verification).<br>**Earlier MVP:** There were no balance operations to run concurrently ([#17](https://github.com/aspyring/leave/issues/17)).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa21"></a>QA21 · **Pass**<br>Public holiday | Use a range containing a seeded weekday holiday in each of 2026 and 2027; compare the seeded dates with the verified official source.<br>**Expected:** Holiday is excluded from the working-day total. | [22 Dec · Records](#q20-persist): SQL and API: 15 dates in 2026 and 16 in 2027. Christmas and provisional Eid each reduced a saved range to two days. The [published-source comparison](./docs/evidence/Extensions.md#public-holiday-verification) is historical.<br><br>**Earlier (Pass):** Originally deferred. On 21 December 2026 the [holiday checks](./docs/evidence/Extensions.md#public-holiday-verification) verified both years against the notices and saved charges. |
| <a name="qa22"></a>QA22 · **Pass**<br>Unsupported holiday year | Submit requests in 2025 and 2028 (use a controlled clock where needed).<br>**Expected:** The API rejects both requests with clear feedback. | [22 Dec · HTTP](#q20-api): Controlled API tests rejected 2025 and 2028. A direct 2028 Saturday also returned 400. The live picker only offers supported years.<br><br>**Earlier (Pass):** Originally deferred. On 21 December 2026 the [holiday checks](./docs/evidence/Extensions.md#public-holiday-verification) verified both unsupported years with a controlled clock. |
| <a name="qa23"></a>QA23 · **Not Tested**<br>Pending edits | Edit own pending request dates/type; attempt edit of another owner or terminal request.<br>**Expected:** Only valid owner edits succeed; any reservation is adjusted correctly. | [22 Dec · Scope](#q20-scope): Not Tested. There is no pending editor under [D63](#d63), so neither edits nor transfer of reservations can be exercised.<br><br>**Earlier (Not tested):** [FR-11](#fr-11) was originally deferred and then descoped on 22 December ([D63](#d63)). Employees cannot edit requests.<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa24"></a>QA24 · **Pass** (stale decision only)<br>Invalid or stale edit | Submit an invalid edit; if editing is delivered, race an edit against a decision using stale request details.<br>**Expected:** An invalid edit leaves all stored data unchanged. A stale decision returns HTTP 409, leaves the request unchanged and prompts a fresh review. | [22 Dec · Tests](#q20-races): Stale decision: **Pass**. The browser required a new review after cancellation and the API returned 409 for a changed version. Invalid edits and edit races: **Not Tested** under [D63](#d63).<br><br>**Earlier (Partial):** The stale-decision tests passed and the browser recovered after cancellation. Following [D63](#d63), neither editing nor an edit competing with a decision was tested ([FR-11](#fr-11)).<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa25"></a>QA25 · **Pass**<br>Half days | Submit AM and PM on one working date; duplicate AM; overlap a full day; try a multi-date or non-working-day half day.<br>**Expected:** Valid halves count as 0.5; invalid combinations are blocked. | [22 Dec · Browser](#q20-journeys): Browser, SQL and tests: Annual AM and Sick PM on 8 January each saved 0.5. Both together blocked the day. Duplicate, multi-date and non-working halves failed.<br><br>**Earlier (Pass):** Originally deferred. On 21 December 2026 the [period matrix, API and browser checks](./docs/evidence/Extensions.md#half-day-verification) verified [FR-12](#fr-12).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |

### Setup, concurrency and delivery evidence

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa26"></a>QA26 · **Pass**<br>Clean checkout | Clone into a new directory and follow setup instructions exactly; inspect Compose port bindings and database exposure.<br>**Expected:** All services start; migrations, seed accounts and documented URLs work; only frontend/API loopback ports are published and PostgreSQL has no host port. | [22 Dec · Records](#q20-persist): Retained [clean-clone evidence](./docs/evidence/Setup.md#clean-checkout-verification). Fresh isolated builds verified startup, private PostgreSQL and loopback bindings including the additional Mailpit UI approved in [D57](#d57). Final unaided setup remains [#24](https://github.com/aspyring/leave/issues/24).<br><br>**Earlier (Pass):** The agent verified a clean local clone, default URLs, loopback bindings, private database, migrations and three successful sign-ins.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa27"></a>QA27 · **Pass**<br>Repeatable seed | Restart or rerun the documented non-destructive seed process.<br>**Expected:** No duplicate accounts or overwritten existing requests/balances. | [22 Dec · Records](#q20-persist): Independent SQL: all three users, two leave types, 31 holidays, 14 requests and eight balances survived repeated startup unchanged.<br><br>**Earlier (Pass):** User, leave type and request checksums were unchanged after restart. Balances were not implemented.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression)<br>[Later balance checks](./docs/evidence/Extensions.md#leave-balance-verification) |
| <a name="qa28"></a>QA28 · **Pass**<br>Credential and configuration review | Inspect password persistence, example configuration and tracked files.<br>**Expected:** Passwords are hashed; no real credentials or secrets are tracked. | [22 Dec · HTTP](#q20-api): Review and SQL: three distinct password verifiers, ignored local environment file, tracked example and no exposed secret identified in reviewed changes.<br><br>**Earlier (Pass):** The review covered PasswordHasher and hash upgrades, distinct stored employee hashes, the tracked example and the ignored local configuration. No real credential was identified in the files reviewed.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa29"></a>QA29 · **Pass**<br>Concurrent decisions | Send competing approval and rejection calls for one pending request.<br>**Expected:** Only one succeeds; the competing stale decision returns HTTP 409; decision metadata and any balance remain consistent. | [22 Dec · Tests](#q20-races): Two authenticated reviewers: one 200 and one 409. Only the winner supplied saved metadata and a notification attempt.<br><br>**Earlier (Pass):** Approval returned 200 and rejection returned 409. Only one decision was stored, at version 2. The coordinated two-reviewer test passed.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa30"></a>QA30 · **Pass**<br>Usability and accessibility | Use keyboard for both roles; exercise loading, empty lists, invalid input and API failure.<br>**Expected:** Controls remain accessible and feedback explains the state and next action. | [22 Dec · Browser](#q20-journeys): Browser: both roles traversed controls by keyboard. Loading, empty, invalid, retry and confirmed states remained distinct.<br><br>**Earlier (Pass):** The agent used the keyboard and observed loading, empty lists, validation and a queue failure. Refresh restored the queue.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa31"></a>QA31 · **Fail**<br>Delivery traceability | Inspect tracker snapshots, task dependencies, task completion checks, commits and merged PR.<br>**Expected:** Required history and validation evidence are accessible. | [22 Dec · Review](#q20-handover): Review failed the full evidence criterion. The board and merge history exist, but dated board evidence and explicit candidate self-review are incomplete.<br><br>**Earlier (Partial):** The agent inspected the board, dependencies, initial image, commits and pull request validation. The capture date, progress and final board evidence and explicit self-review were incomplete.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa32"></a>QA32 · **Fail**<br>Handover review | Review README against the [submission readiness](#submission-readiness) checklist, final regression results, defects, retests, actual effort, AI record and evidence.<br>**Expected:** Required sections are complete; claims match observations and links resolve. | [22 Dec · Review](#q20-handover): The clock log supplied in [docs/evidence/log.csv](./docs/evidence/log.csv) records 1,404.5 minutes (23 hours 24.5 minutes) across 17–21 December. The README now includes an explicitly estimated phase allocation; the source log does not time individual activities within mixed sessions. Handover remains incomplete because candidate manual QA, final diagrams and README reconciliation, the unaided clean checkout and submission evidence remain open. These are not application failures.<br><br>**Earlier (Partial):** The agent reviewed the checklist. Candidate QA, the time log, final diagrams, placeholders, evidence and the final link review remained open at that point. The log is now recorded and allocated, but the remaining checklist criteria are not complete.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa33"></a>QA33 · **Pass**<br>Automated API integration checks (Should) | Run the documented xUnit/WebApplicationFactory suite against isolated PostgreSQL Testcontainers fixtures; record the command, commit, test counts and outcomes, including concurrent operations.<br>**Expected:** Applicable high-risk checks in [verification plan](#automated-api-integration-tests) pass; any failed, deferred or omitted checks are disclosed. Manual QA is recorded separately. | [22 Dec · Build](#q20-build): Automated: the complete Release suite passed 248 tests with no failures or skips. A focused repeat passed 54, not 54 additional tests.<br><br>**Earlier (Pass):** At [74b97ea](https://github.com/aspyring/leave/commit/74b97ea) the Release suite recorded 159 passes, 0 failures and 0 skips, including competing PostgreSQL operations and rollback. Optional rules were deferred.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |

### Session security, dates and consistency

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa34"></a>QA34 · **Pass**<br>Session lifecycle and cookie policy | Check sign-in, cookie flags, expiry, sign-out and storage using the [session procedure](#session-procedure).<br>**Expected:** Only the API manages the session. A reload retains a valid session, and an expired or cleared session requires sign-in. The JWT must not be exposed. | [22 Dec · HTTP](#q20-api): Browser and API: reload retained identity. Logout cleared access. Cookie attributes and controlled one-hour expiry passed. A [natural browser check](#q20-api) on the baseline returned 401 after 3,599.728 seconds.<br><br>**Earlier (Pass):** Local cookie and storage checks, direct login, expiry, logout, cache prevention and HTTPS test-host checks passed. No deployed site was tested.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa35"></a>QA35 · **Pass**<br>Credentialed CORS and CSRF | Follow the [origin and header procedure](#origin-and-header-procedure) through the browser and direct API calls.<br>**Expected:** Only trusted, correctly formed changes succeed. Invalid unsafe requests return 403 without changing state. | [22 Dec · HTTP](#q20-api): Browser and API: credentialed preflight allowed only the trusted origin. Invalid unsafe calls returned 403 and the stored state was identical.<br><br>**Earlier (Pass):** The API accepted the configured origin during preflight and allowed valid changes with the required header. Invalid origin or header combinations were rejected without changing the data. GET and the unsupported HEAD request left the list unchanged. Automated tests covered all write paths.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa36"></a>QA36 · **Pass**<br>Zero working days | Submit a weekend-only range; if holidays are delivered, submit a holiday-only range.<br>**Expected:** API rejects each request; no request or balance change is persisted. | [22 Dec · Browser](#q20-journeys): Browser, API and SQL: holiday-only and weekend-only requests had no working days. Both returned 400 without an insertion or balance change.<br><br>**Earlier (Pass):** The browser and API rejected weekend-only dates without saving a request. The initially deferred holiday-only case [passed on 21 December 2026](./docs/evidence/Extensions.md#public-holiday-verification).<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa37"></a>QA37 · **Pass**<br>Cross-year request | Submit a range from December 2026 to January 2027 using a controlled date before the start; repeat for an edit if delivered.<br>**Expected:** Clear rejection; no request or balance change is persisted. | [22 Dec · Browser](#q20-journeys): Browser and API: 31 December–4 January produced same-year guidance and a direct 400. Editing is excluded under [D63](#d63).<br><br>**Earlier (Pass):** Both the controlled backend test and the direct December 2026 to January 2027 submission rejected the range without saving it. Editing was deferred.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa38"></a>QA38 · **Pass**<br>Yearly balance isolation | With balances delivered, inspect both years and types; submit, approve, reject and cancel requests in each year; rerun seeding. If editing is delivered, move a pending request to another supported year and test insufficient destination balance.<br>**Expected:** Only the relevant allocation changes; no carry-over or duplicate seed; a valid edit transfers the reservation atomically and an invalid edit leaves both allocations unchanged. | [22 Dec · Records](#q20-persist): SQL and tests: 2026 and 2027 transitions affected only the matching type and year. No carry-over or reseed drift. Edit transfers were not tested under [D63](#d63).<br><br>**Earlier (Pass):** The agent verified both types and years through decisions, cancellation and restart. Editing is not delivered. [Balance evidence](./docs/evidence/Extensions.md#leave-balance-verification).<br>**Earlier MVP:** Yearly allocations were not implemented ([#17](https://github.com/aspyring/leave/issues/17)).<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa49"></a>QA49 · **Pass**<br>Existing MVP balance initialisation and reconciliation | Upgrade a dummy MVP database with mixed statuses. Restart with missing, inconsistent, unsupported and excessive records.<br>**Expected:** Preserve history, count active durations once, create missing rows and report conflicts without silent repair. | [22 Dec · Tests](#q20-races): PostgreSQL upgrade tests preserved history, initialised missing consumption once and reported conflicts rather than silently repairing them.<br><br>**Earlier (Pass):** The agent verified six [upgrade cases](./backend.tests/LeaveBalanceUpgradeTests.cs) and [concurrent initialisation](./backend.tests/LeaveBalanceConcurrencyTests.cs). The normal database was not inspected or upgraded. |
| <a name="qa39"></a>QA39 · **Pass**<br>Concurrent overlapping requests | Submit simultaneous overlapping requests for the same employee using different leave types; inspect database state.<br>**Expected:** At most one succeeds; no active overlap or partial balance update is persisted. | [22 Dec · Tests](#q20-races): PostgreSQL tests: after waiting, the second writer rechecked overlap. Different types did not permit conflicting active reservations.<br><br>**Earlier (Pass):** For different leave types on 5 April, one call returned 201 and the other 409. Only one active row remained. Coordinated submission tests passed. Balances were not implemented.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression)<br>[Later balance checks](./docs/evidence/Extensions.md#leave-balance-verification) |
| <a name="qa40"></a>QA40 · **Pass**<br>Mauritius date boundary and timestamp display | Freeze the clock at 20:30 UTC (00:30 next day in Mauritius); submit requests for the previous and current Mauritius dates using working-day fixtures; inspect stored dates and decision timestamps.<br>**Expected:** Previous local date is rejected; valid current local date is accepted; leave dates remain unchanged, timestamps persist in UTC and display in Mauritius time. | [22 Dec · Browser](#q20-journeys): Browser and controlled API tests: the mounted form rejected yesterday at 20:00 UTC. Date-only values and UTC+4 decision times agreed with SQL.<br><br>**Earlier (Pass):** With separate controlled clocks, the API and UI rejected 5 April and accepted 6 April. The stored date was unchanged. The UI displayed the UTC decision time at UTC+4.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |

### Build, design and user experience

| Scenario and result | Procedure and expected result | Observation and evidence |
|---|---|---|
| <a name="qa41"></a>QA41 · **Pass**<br>Version pinning and strict TypeScript | Inspect manifests, lockfiles, Docker image tags and TypeScript configuration; record runtime versions; run frontend type check and frontend/backend builds.<br>**Expected:** Compatible confirmed major versions are used; exact versions are recorded and pinned; no floating latest tags; strict type checking and builds succeed. | [22 Dec · Build](#q20-build): Review and builds: the pinned SDK, lockfiles, strict type checks, Release builds and production images passed.<br><br>**Earlier (Pass):** The agent reviewed lockfiles, strict TypeScript, .NET SDK 10.0.404 on the host and 10.0.405 in the image, ASP.NET runtime 10.0.16, PostgreSQL 18.7, Node.js 24.13.0, Next.js 16.5.3, React 19.3.1 and TypeScript 5.9.3. Builds and checks passed.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa42"></a>QA42 · **Pass**<br>Layered backend review | Follow the [backend review procedure](#backend-review-procedure).<br>**Expected:** The API owns access and business rules. The browser calls it directly. | [22 Dec · Build](#q20-build): Source and browser: credentialed calls went directly to the API. The balance service participated in the request transaction and notification followed disposal.<br><br>**Earlier (Pass):** The agent traced the three workflow controllers, role checks, DTO mapping, shared transactional service, pure calculator, request-scoped EF Core context and direct browser calls. The optional balance helper was absent.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression)<br>[Later balance checks](./docs/evidence/Extensions.md#leave-balance-verification) |
| <a name="qa43"></a>QA43 · **Pass**<br>Lightweight performance (Should) | Warm up local Compose; seed 1,000 dummy requests; exercise representative API reads and writes with 10 concurrent authenticated users; time representative page loads. Record machine, workload, tool, sample count and timings.<br>**Expected:** API p95 at or below 500 ms; typical page loading within 2 seconds; no unexpected server errors. | [22 Dec · Load](#q20-performance): Measured ten-user run: 3,000 direct requests at 9.28 ms median and 16.90 ms p95. The slowest median across four views was 375.83 ms. No unexpected errors or business conflicts occurred.<br><br>**Earlier (Not tested):** The planned workload was deferred ([D27](#d27)). Regression timings do not establish application performance.<br>[Scope](#scope-boundaries-and-open-decisions) · [Status](#known-limitations) |
| <a name="qa44"></a>QA44 · **Pass**<br>Selected accessibility and responsive criteria | Inspect desktop/tablet layouts, keyboard traversal, visible focus, associated labels, contrast, text status indicators, error association and dialog focus.<br>**Expected:** Selected criteria in [NFR-06](#nfr-06) are met; no claim of full WCAG compliance. | [22 Dec · Browser](#q20-journeys): Chromium: 48 scans had no reported violations. All 288 width samples passed. The selected checks do not certify WCAG compliance.<br><br>**Earlier (Pass):** Earlier, the agent sampled keyboard navigation, layouts, focus outlines, error associations, dialogs, contrast and axe results. The earlier check was partial. On 22 December the agent completed the [selected matrix](./docs/evidence/Accessibility.md#frontend-accessibility-verification) in both themes.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) The [colour follow-up](./docs/evidence/Accessibility.md#colour-and-calendar-follow-up) repeated the browser matrix. |
| <a name="qa45"></a>QA45 · **Pass**<br>Error contract and safe logging | Exercise invalid input, unauthenticated/forbidden access, absent resource, stale state and controlled unexpected error; inspect Docker logs and exercise relevant startup and failure events.<br>**Expected:** Appropriate 400/401/403/404/409/500 responses using ProblemDetails where applicable; actionable UI feedback, correlated structured logs, no exposed stack traces, credentials, JWTs or sensitive leave reasons. | [22 Dec · HTTP](#q20-api): Direct API, logs and test host: ProblemDetails, safe correlated 500 handling and recovery passed. No sample secret or synthetic reason was found in the inspected logs.<br><br>**Earlier (Pass):** The agent verified ProblemDetails for 400, 401, 403, 404, 409 and 500, startup failure, matching log entries, manager recovery and safe error handling.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa46"></a>QA46 · **Pass**<br>Role-specific navigation and focused views | Sign in as both roles; inspect default dashboard and links; visit the other role's protected route; check optional screens only when delivered.<br>**Expected:** Each role lands on its permitted dashboard with shared layout and relevant actions; forbidden routes cannot reveal protected data; optional screens match delivered scope. | [22 Dec · Browser](#q20-journeys): Browser: both wrong-role routes returned to the authorised dashboard. Shared decision history was read-only and personal filters stayed local.<br><br>**Earlier (Pass):** Each role returned to its own dashboard when visiting the other role’s route. No optional links appeared.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa47"></a>QA47 · **Pass**<br>Action feedback and confirmation | Exercise valid and invalid submission, edit if delivered, approve, reject and cancel; dismiss then confirm each terminal dialog; simulate slow response, API failure, stale version and session expiry.<br>**Expected:** Field errors and persistent failures are actionable; success toast and refreshed data match persistence; pending mutation controls prevent duplicate clicks; dismissing confirmations causes no mutation; conflict prompts review again; expiry explains reauthentication. | [22 Dec · Browser](#q20-journeys): Browser: dismissal, delayed reads, stale confirmation, interrupted submission and a lost committed rejection gave distinct feedback. Editing was excluded under [D63](#d63).<br><br>**Earlier (Pass):** The agent dismissed and then confirmed all three final actions. The checks included delayed submission, stale approval, an API outage and browser session expiry. Editing was deferred.<br>[Agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="qa48"></a>QA48 · **Pass**<br>Same-profile multi-tab authentication | Sign in as an employee in one tab. In another tab in the same browser profile, sign out and sign in as a manager, then return to the original tab.<br>**Expected:** The previous employee dashboard is no longer visible and the login page is displayed. | [22 Dec · Browser](#q20-journeys): Browser: a fresh role switch initially opened the other dashboard. After [B28](#b28), sign-in replaced the old form and the other tab retained manager access.<br><br>**Earlier (Pass):** **Candidate:** the original tab showed the login page, with no stale employee dashboard visible. Direct API authorisation was not exercised in this check.<br>[Candidate multi-tab check](#candidate-manual-qa--multi-tab-authentication) |

#### Decision notification scenarios

| Scenario | Procedure and expectation | Agent results, 22 December and earlier |
|---|---|---|
| <a name="qa50"></a>QA50 · **Pass** | Approve reserved leave. Only the owner should receive one local capture with manager details, no reason and no further deduction. | [22 Dec · Delivery](#q20-mail): Browser, SQL and Mailpit: `#1` sent one Morning approval to Employee 1, with no further deduction.<br><br>**Earlier (Pass):** [Approval](./docs/evidence/decision-email-approved.png) and [database check](./docs/evidence/Extensions.md#decision-email-verification). |
| <a name="qa51"></a>QA51 · **Pass** | Reject leave with a reason. Compare the trimmed text, encoded HTML and restored reservation. | [22 Dec · Delivery](#q20-mail): SQL and Mailpit: `#8` returned 0.5 Sick day. Plain text preserved the trimmed reason; HTML encoded its delimiters.<br><br>**Earlier (Pass):** [Rejection](./docs/evidence/decision-email-rejected.png), [employee view](./docs/evidence/decision-email-employee.png) and [encoding tests](./backend.tests/LeaveDecisionEmailTemplateTests.cs). |
| <a name="qa52"></a>QA52 · **Pass** | Check full and half days, both periods, a historical charge and a UTC instant crossing local midnight. | [22 Dec · Delivery](#q20-mail): API, Mailpit and tests: both periods, full days, historical charges and the controlled UTC date boundary passed.<br><br>**Earlier (Pass):** [Template tests](./backend.tests/LeaveDecisionEmailTemplateTests.cs) and [saved duration tests](./backend.tests/LeaveDecisionNotificationTests.cs) matched the original charge and Mauritius date. |
| <a name="qa53"></a>QA53 · **Pass** | Race decisions and cancellation, then exercise stale, duplicate, denied and rolled-back writes. Only a winning decision may notify. | [22 Dec · Tests](#q20-races): Tests and inbox: only a committed decision could notify. Denials, cancellations, stale retries and rolled-back operations generated no additional capture.<br><br>**Earlier (Pass):** [Manager races](./backend.tests/ManagerLeaveConcurrencyTests.cs), [cancellation](./backend.tests/CancellationConcurrencyTests.cs), [balance faults](./backend.tests/LeaveBalanceConcurrencyTests.cs) and [API denials](./backend.tests/LeaveDecisionNotificationTests.cs) produced the expected counts. |
| <a name="qa54"></a>QA54 · **Pass** | Pause delivery, lock the employee independently, disconnect the client and exercise disabled capture, lookup failure, timeout and SMTP failure. Expect a committed decision without replay. | [22 Dec · Delivery](#q20-mail): Browser, SQL and tests: both offline decisions returned 200 with success feedback. The lock was free during delivery and neither message replayed.<br><br>**Earlier (Pass):** [Boundary tests](./backend.tests/DecisionEmailBoundaryTests.cs) and [outage retest](#b15) passed. |
| <a name="qa55"></a>QA55 · **Pass** | Inspect both MIME alternatives, recipient and network bindings. Restart and recreate Mailpit without deleting its volume. | [22 Dec · Records](#q20-persist): SMTP test and Mailpit: both alternatives were present. All eight message identifiers and content digests survived the three recovery operations.<br><br>**Earlier (Pass):** [Real SMTP test](./backend.tests/MailpitIntegrationTests.cs) and [Compose checks](./docs/evidence/Extensions.md#decision-email-verification) confirmed capture and retention. |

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

The [authentication regression](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification) explains why a previously displayed view can lag a session change until the next check. The candidate observed the original tab on return, not continuously during the switch.

### Earlier verification by stage

Results apply to the revision tested. Test counts are not cumulative.

| Verification stage | Detailed results |
|---|---|
| <a name="infrastructure-verification"></a>Infrastructure verification | [View evidence](./docs/evidence/Setup.md#infrastructure-verification) |
| <a name="clean-checkout-verification"></a>Clean-checkout verification | [View evidence](./docs/evidence/Setup.md#clean-checkout-verification) |
| <a name="mandatory-mvp-regression"></a><a name="must-have-coverage"></a><a name="new-execution-evidence"></a><a name="automated-regression-tests"></a><a name="browser-automation"></a><a name="direct-api-and-database-checks"></a><a name="diagnostics-and-time-boundaries"></a><a name="risk-review-and-release-gate"></a>Mandatory MVP regression | [View evidence](./docs/evidence/MVP.md#mandatory-mvp-regression) |
| <a name="delivery-position-on-18-december-2026"></a>Delivery position on 18 December 2026 | [View evidence](./docs/evidence/MVP.md#delivery-position-on-18-december-2026) |
| <a name="issue-7-database-verification"></a>Issue #7 database verification | [View evidence](./docs/evidence/Implementation.md#issue-7-database-verification) |
| <a name="issue-8-authentication-verification"></a>Issue #8 authentication verification | [View evidence](./docs/evidence/Implementation.md#issue-8-authentication-verification) |
| <a name="issue-9-employee-request-verification"></a>Issue #9 employee request verification | [View evidence](./docs/evidence/Implementation.md#issue-9-employee-request-verification) |
| <a name="issue-10-manager-endpoint-verification"></a>Issue #10 manager endpoint verification | [View evidence](./docs/evidence/Implementation.md#issue-10-manager-endpoint-verification) |
| <a name="issue-12-frontend-authentication-verification"></a>Issue #12 frontend authentication verification | [View evidence](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification) |
| <a name="issue-13-employee-frontend-verification"></a>Issue #13 employee frontend verification | [View evidence](./docs/evidence/Implementation.md#issue-13-employee-frontend-verification) |
| <a name="issue-14-manager-frontend-verification"></a>Issue #14 manager frontend verification | [View evidence](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification) |
| <a name="issue-15-cancellation-verification"></a>Issue #15 cancellation verification | [View evidence](./docs/evidence/Implementation.md#issue-15-cancellation-verification) |
| <a name="issue-16-decision-metadata-verification"></a>Issue #16 decision metadata verification | [View evidence](./docs/evidence/Implementation.md#issue-16-decision-metadata-verification) |
| <a name="issue-18-working-day-consistency"></a>Issue #18 working-day consistency | [View evidence](./docs/evidence/Implementation.md#issue-18-working-day-consistency) |
| <a name="leave-balance-verification"></a>Leave balance verification | [View evidence](./docs/evidence/Extensions.md#leave-balance-verification) |
| <a name="public-holiday-verification"></a>Public holiday verification | [View evidence](./docs/evidence/Extensions.md#public-holiday-verification) |
| <a name="half-day-verification"></a>Half-day verification | [View evidence](./docs/evidence/Extensions.md#half-day-verification) |
| <a name="decision-email-verification"></a>Decision email verification | [View evidence](./docs/evidence/Extensions.md#decision-email-verification) |
| <a name="manager-history-verification"></a>Manager history verification | [View evidence](./docs/evidence/Extensions.md#manager-history-verification) |
| <a name="frontend-accessibility-verification"></a><a name="colour-and-calendar-follow-up"></a><a name="browser-evidence"></a><a name="results-and-limits"></a><a name="running-the-accessibility-regression"></a>Frontend accessibility verification | [View evidence](./docs/evidence/Accessibility.md#frontend-accessibility-verification) |
| <a name="final-frontend-coverage-audit"></a><a name="entry-sessions-and-appearance"></a><a name="employee-home-and-request-details"></a><a name="new-request-and-calendar"></a><a name="manager-review-history-and-notifications"></a><a name="final-regression-evidence"></a><a name="audit19-results"></a>Final frontend coverage audit | [View evidence](./docs/evidence/Accessibility.md#final-frontend-coverage-audit) |

<a name="10-defects-fixes-and-retests"></a>

## 20. Defects, fixes and retests

The agent did not reproduce any new defect in the mandatory workflow at [74b97ea](https://github.com/aspyring/leave/commit/74b97ea) during the [regression](./docs/evidence/MVP.md#mandatory-mvp-regression). [B1](#b1)–[B9](#b9) below are historical fixes and retests. Missing self-review evidence and incomplete handover records are disclosed in [section 17](#17-task-tracking-and-evidence) and [section 21](#21-status-and-limitations), not counted as product fixes.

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
| <a name="b10"></a>B10<br>[QA47](#qa47) | At zero availability, a request for one day displayed “1 days”. | The API now formats each amount independently. The agent checked the lifecycle assertion and browser response: “Requested: 1 day. Available: 0 days.” See [balance evidence](./docs/evidence/Extensions.md#leave-balance-verification). | Fixed and retested |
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
| <a name="b25"></a>B25<br>[QA44](#qa44) | Select 4–6 January and hover the end in dark mode. The ghost hover replaced the fill but retained dark text ([original](./docs/evidence/ui19-colour/before-dark-hover.png), 1.34:1). The calendar also painted the interior grey. | Use the filled button variant for selected endpoints and an explicit Indigo interior. The [retest](./docs/evidence/Accessibility.md#colour-and-calendar-follow-up) measured 13.34:1 on dark hover and 9.93:1 on light hover. The keyboard and touch journeys still passed. | Fixed and retested |
| <a name="b26"></a>B26<br>[QA44](#qa44) | With a morning booked, both modes in both themes concatenated the visible number and AM while the accessible name used only the long period. The original empty-period fixture had not exposed this case. | Separate the marker from the number and include the abbreviation, spoken period and full date in the name. The AM matrix and separate PM checks passed, including selection of the free period. | Fixed and retested |
| <a name="b27"></a>B27<br>[QA44](#qa44), [QA47](#qa47) | On 22 December, entering 1,200 consecutive letters in Reject made a 320-pixel dialog scroll across 11,538 pixels. The content-sized textarea forced its grid item beyond the dialog. | Let the [reason wrapper](./frontend/src/components/decision-dialog.tsx) shrink without limiting the text. The [browser retest](./docs/evidence/Accessibility.md#audit19-results) found no horizontal overflow at 320, 768 or 1,280 pixels. The manager confirmed rejection and the owner read the full reason. | Fixed and retested |
| <a name="b28"></a>B28<br>[QA48](#qa48), [FR-01](#fr-01), [K3.8](#k3-8) | Open an employee form. In a second tab sign out and sign in as manager before the first tab rechecks. The first tab accepted the next successful identity check and opened the manager queue instead of sign-in. The old employee form was removed. | The [session provider](./frontend/src/components/auth-provider.tsx) now distinguishes a change of role from same-role replacement. It clears the local view, not the shared cookie. The [two-tab retest](#q20-journeys) showed sign-in and a working manager refresh. | Fixed and retested |

<a name="11-status-and-limitations"></a>

## 21. Status and limitations

The [final regression](#qa20-final) covered submission, approval, rejection, cancellation and retrieval of saved outcomes. The [infrastructure checks](./docs/evidence/Setup.md#infrastructure-verification) and [agent regression](./docs/evidence/MVP.md#mandatory-mvp-regression) describe the automated and direct checks. I separately confirmed [persistence, a change of role across browser tabs and the eleven-point notification review](#candidate-performed-manual-qa). The remaining manual checks and final handover are still open.

| Area | Status | Notes |
|---|---|---|
| Authentication | Verified locally | [API](./docs/evidence/Implementation.md#issue-8-authentication-verification) and [#12 evidence](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification): sign-in, restoration, role navigation, failure recovery and sign-out. |
| Request and decision workflow | Verified locally by automation | Both browser journeys, competing managers, ambiguous writes and retained records after restart. See [#14 evidence](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification). |
| Access rules | Backend verified | Role and ownership checks, pending-only manager review and manager eligibility rechecks. See [#10 evidence](./docs/evidence/Implementation.md#issue-10-manager-endpoint-verification). |
| [Decision email](#fr-13) | Verified locally | [Approval, rejection and outage evidence](./docs/evidence/Extensions.md#decision-email-verification). The dashboard remains authoritative. |
| [Manager history](#fr-10) | Verified locally | [#47](https://github.com/aspyring/leave/issues/47) [history verification](./docs/evidence/Extensions.md#manager-history-verification). |
| Frontend screens | [Redesign verified locally](./docs/evidence/Accessibility.md#frontend-accessibility-verification) | [Employee](./docs/evidence/Implementation.md#issue-13-employee-frontend-verification) and [manager](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification) views. [Cancellation](./docs/evidence/Implementation.md#issue-15-cancellation-verification) verified. [Decision metadata](./docs/evidence/Implementation.md#issue-16-decision-metadata-verification) verified. [Working-day consistency](./docs/evidence/Implementation.md#issue-18-working-day-consistency) verified. [Balances](./docs/evidence/Extensions.md#leave-balance-verification) verified for [#17](https://github.com/aspyring/leave/issues/17). |
| Docker Compose startup | Verified locally | Clean clone verified on default loopback ports; see [setup evidence](./docs/evidence/Setup.md#clean-checkout-verification). |
| Migrations and sample data | Verified locally | [Balance migration and reconciliation](./docs/evidence/Extensions.md#leave-balance-verification), core PostgreSQL schema, startup migration, and repeatable demo account and leave-type seeding. See [issue #7 database verification](./docs/evidence/Implementation.md#issue-7-database-verification). |
| Public holidays | Verified locally | [Both years, API, browser and upgrade evidence](./docs/evidence/Extensions.md#public-holiday-verification). Eid-Ul-Fitr in 2027 is [provisional](#d53). |
| Half days and date picker | Verified locally | [Period selection, fractional charges, both roles and accessibility samples](./docs/evidence/Extensions.md#half-day-verification). |
| [Local performance](#nfr-11) | Met the local targets | See the [ten-user measurements](#q20-performance). These are not production capacity estimates. |

### Known limitations

- **Leave balances.** The fixed 2026 and 2027 allocations do not roll forward. After 2027 no future leave can be submitted until another year is approved and provisioned ([D50](#d50)). The [upgrade procedure](./docs/Database-upgrade.md#upgrading-an-existing-database) explains when inconsistent data blocks startup. Displayed amounts can change between refresh and submission. See the [statutory limitations](#a1).
- Overlap protection depends on every application writer acquiring the same employee lock before reading or changing leave state. Direct SQL writes can bypass business rules. Sustained lock contention can exceed the existing three-second command timeout ([K4.1](#k4-1)); clients should check the saved list before resubmitting after an uncertain failure.
- The self-issued JWT is an assessment choice ([K3.1](#k3-1)); Microsoft [recommends standards-based OAuth/OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) for production authentication through a dedicated identity provider (OpenID Connect, or OIDC, on top of OAuth). The local HTTP exception and shared demo password are not for production; login throttling and stronger account protections are deferred ([K3.2](#k3-2), [K3.9](#k3-9)).
- Logout deletes the cookie but cannot revoke a copied token until expiry ([D16](#d16), [K3.6](#k3-6)). Session restoration, employee request creation and manager reads and decisions check whether the account still has the expected role. The check does not lock the manager row, so a role change outside the application can still occur before the transaction commits. Employee reads still trust a validated role claim until expiry ([K3.7](#k3-7)). Cookies are not port-isolated ([K3.8](#k3-8)).
- The planned scope excludes statutory eligibility, accrual and carry-over; cross-year requests are rejected. No full legal or WCAG compliance is claimed.
- General manager decision history is implemented; [employee-specific history](#idea-02) is deferred. [Decision emails](#fr-13) are local, shared and best-effort, not guaranteed external delivery.
- **A lost decision response.** If the connection drops just after a manager approves a request, it may disappear from the queue. The queue alone cannot tell the manager whether it was approved, rejected or cancelled. I would not treat an empty queue as proof of approval. A draft rejection reason is held in memory and is lost on reload, session loss or a version change. Editing is not implemented.

### Assessment evidence still to reconcile

- The planning answers describe the intended product. The application excludes weekends and public holidays from new leave charges and tracks balances, including single-date half days, but does not support editing. Managers can filter shared decisions by outcome but cannot search by employee. See [FR-08](#fr-08), [FR-09](#fr-09), [FR-10](#fr-10), [FR-11](#fr-11) and [FR-12](#fr-12).
- [NFR-10](#nfr-10) and [D33](#d33) describe manual frontend QA. Later evidence also records retained Playwright checks and automated calculation tests. These supplement rather than replace the candidate’s manual checks.
- The original **Partial** observations remain historical. The [current assessment](#qa20-final) separates the excluded cases in [QA24](#qa24) and records the unmet evidence criteria in [QA31](#qa31) and [QA32](#qa32). Their observations identify the remaining checks. The later [QA44](#qa44) update preserves the earlier partial finding. The dated [scope decision](#d63) supersedes the earlier edit proposal. The matrix links to scope and current limitations instead.
- [QA40](#qa40) was partial in the earlier decision check and passed in the later regression using separate controlled clocks. That is not evidence of a single synchronised browser and server run.

No unresolved application defect was recorded after [B28](#b28). The failures in [QA31](#qa31) and [QA32](#qa32) concern evidence. The [clock log](#actual-effort) covers 17–21 December, not a complete submission record. Explicit pull request self-review, final board evidence, outstanding candidate checks and submission remain unconfirmed.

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

<a name="12-effort-and-ai-record"></a>

## 22. Effort and AI record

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

The [decision email work](./docs/evidence/Extensions.md#decision-email-verification) included SMTP integration, failure isolation, browser checks and the [resolver retest](#b15). The 21 December 21:32 entry described starting Mailpit and implementing this notification work. Its estimated backend/frontend time is included below, but the log does not isolate a #26 subtotal.

The [#47](https://github.com/aspyring/leave/issues/47) work covered the shared read, dashboard, regression checks and [history verification](./docs/evidence/Extensions.md#manager-history-verification). The 21 December 21:32 entry mentions manager history and its estimated backend/frontend allocation includes this work; the log does not give a separate issue duration.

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

### Agent execution times

The agent began the implementation baseline at 00:26 Mauritius time on 22 December, after the design review. Work included theme integration, employee and manager changes, browser checks, defect retests and evidence. The first implementation session ran until about 00:56. The agent resumed evidence and documentation work at 04:52 after an interruption. The gap is not recorded as work. This is an agent activity record, not a candidate time entry. No candidate clock log was supplied for [#19](https://github.com/aspyring/leave/issues/19).

At 05:07 Mauritius time the agent began the [colour follow-up](./docs/evidence/Accessibility.md#colour-and-calendar-follow-up). No candidate time was inferred from this session.

On 22 December the agent also completed the [frontend coverage audit](./docs/evidence/Accessibility.md#final-frontend-coverage-audit), including targeted failure checks, a dialog fix and a final regression. This is not candidate manual QA.

**22 December, Mauritius.** The agent began [#20](https://github.com/aspyring/leave/issues/20) execution at 10:21. The first timed workload ran from 10:31:30 to 10:41:30 and the post-fix assessment from 10:49:19 to 10:59:19, alongside other work. The natural expiry observation ended at 11:25. Through cleanup and evidence review at 11:26, elapsed time was approximately 65 minutes, including concurrent checks and waiting. This is elapsed agent activity, not candidate hours.

### AI tools used

I used ChatGPT Astra to help organise the requirements and compare options. Codex helped implement the application, write tests, run checks and edit this report. I’ve separated [my manual checks](#candidate-performed-manual-qa) from the [agent’s regression](./docs/evidence/MVP.md#mandatory-mvp-regression) so that it is clear who verified what.

The table records each contribution at the time it was made. A pending review refers to that stage. Agent activity is not counted as my own time.

| Tool | Contribution | Verification and outstanding review at the time |
|---|---|---|
| Codex ([#20](https://github.com/aspyring/leave/issues/20)) | Ran the [regression](#qa20-final), corrected [B28](#b28), prepared the isolated load fixture and consolidated evidence. | Repeated the full suites, browser journey, SQL reconciliation, recovery and [timed workload](#q20-performance). Candidate review and [handover](#q20-handover) remain separate. |
| ChatGPT | Requirements consolidation, planning alternatives, decision log and documentation updates. | Candidate confirmed [D12](#d12)–[D36](#d36); internal Markdown links and table structure checked during consolidation. At that stage, candidate review of the final files and all application verification were still pending. |
| Codex + Microsoft Learn MCP | Drafted and implemented [#8](https://github.com/aspyring/leave/issues/8) with candidate-approved refinements; verified ASP.NET Core 10 cookie, JWT, CORS, authorisation and test-host APIs against official docs. | Reviewed diffs, ran locked builds, real PostgreSQL tests, Compose/API checks and direct browser verification. Candidate review and full leave workflow QA remain pending. |
| Codex + Microsoft Learn MCP ([#9](https://github.com/aspyring/leave/issues/9)) | Planned and implemented the employee API, PostgreSQL integration tests and QA documentation. Context7 was unavailable; official PostgreSQL/Npgsql documentation supplied provider guidance. | Reviewed the scoped diff, ran baseline and final tests, verified isolated Compose behaviour and persistence, and recorded the [observed evidence](./docs/evidence/Implementation.md#issue-9-employee-request-verification). Candidate review remains pending; no new clock-in/out total supplied. |
| Codex + Microsoft Learn MCP ([#10](https://github.com/aspyring/leave/issues/10)) | Implemented the approved manager API plan, integration tests, logging fix and documentation. Consulted official EF Core and PostgreSQL guidance; Context7 unavailable. | Locked builds, coordinated PostgreSQL tests and isolated Compose checks in [#10 evidence](./docs/evidence/Implementation.md#issue-10-manager-endpoint-verification). Candidate review pending. No time-log estimate inferred. |
| Codex + Context7 and shadcn MCP ([#12](https://github.com/aspyring/leave/issues/12)) | Implemented direct browser authentication, Context, login and role homes. Consulted current framework docs and installed Next.js guides. | Reviewed diffs, ran frontend checks, API regression and isolated browser checks; see [#12 evidence](./docs/evidence/Implementation.md#issue-12-frontend-authentication-verification). Candidate review pending. |
| Codex + Context7 MCP ([#13](https://github.com/aspyring/leave/issues/13)) | Implemented employee UI, API integration, browser probes, fixes and documentation. Consulted React and Next.js docs. | [#13 evidence](./docs/evidence/Implementation.md#issue-13-employee-frontend-verification); candidate review pending. Human effort not measured; no estimate counted as actual time. |
| Codex + Context7 MCP ([#14](https://github.com/aspyring/leave/issues/14)) | Implemented the manager client, shared details, queue, shadcn confirmations and recovery. Used GitHub CLI for scope and Next.js DevTools for diagnostics. | [Automated browser, database and regression evidence](./docs/evidence/Implementation.md#issue-14-manager-frontend-verification). Candidate review and manual QA pending. No clock-in/out data supplied; no human effort inferred. |
| Codex + Context7 MCP ([#15](https://github.com/aspyring/leave/issues/15)) | Read the issue with GitHub CLI, checked EF Core, React and Base UI docs, implemented cancellation, tests and documentation. | Diff review, [Release regression, Playwright, direct HTTP and PostgreSQL checks](./docs/evidence/Implementation.md#issue-15-cancellation-verification). No human clock-in/out data supplied; candidate review pending. |
| Codex ([#16](https://github.com/aspyring/leave/issues/16)) | Inspected GitHub scope, design and existing tests; added manager confirmation details and updated documentation. | [Regression, Playwright, API and SQL evidence](./docs/evidence/Implementation.md#issue-16-decision-metadata-verification). Context7 unavailable; reused existing interfaces. Human time not supplied; candidate review pending. |
| Codex (mandatory regression) | Audited main, GitHub issues and project, ran clean Compose, automated tests, browser, direct HTTP and SQL checks; updated this report. | [Agent evidence and limits](./docs/evidence/MVP.md#mandatory-mvp-regression); candidate review and actual time pending. |
| Codex ([#18](https://github.com/aspyring/leave/issues/18)) | Implemented date assessment, tests, preview and saved confirmation; ran isolated browser, API and SQL checks. | [Evidence](./docs/evidence/Implementation.md#issue-18-working-day-consistency). Context7 unavailable. Human effort not supplied; candidate review pending. |
| Codex (documentation review) | Edited the report, linked project records and helped express the reasoning behind my recorded decisions in the first person. | Documentation checks only. This edit adds no application test results or candidate hours. |
| Codex ([#17](https://github.com/aspyring/leave/issues/17)) | Checked the Ministry consolidation, implemented the migration, reconciliation, request changes and employee interface, and prepared the read-only upgrade report. | The agent ran the [balance checks](./docs/evidence/Extensions.md#leave-balance-verification). Candidate approval of the plan is not a candidate test or a review of the final code. |
| Codex ([#43](https://github.com/aspyring/leave/issues/43)) | Researched the government notices, implemented the calendar and preview, and updated tests and this report. Context7 was unavailable; the agent consulted official EF Core and React documentation. | The candidate independently checked the two calendars and additional-day communiqué and approved the decisions. The [verification](./docs/evidence/Extensions.md#public-holiday-verification) was agent-executed; candidate code review remains separate. |
| Codex ([#39](https://github.com/aspyring/leave/issues/39)) | Implemented the approved period and calendar changes, tested them and recorded [browser and database evidence](./docs/evidence/Extensions.md#half-day-verification). Used shadcn MCP, the Base Nova registry and published DayPicker declarations because Context7 was unavailable. | Agent checks are not candidate QA or human effort. No candidate hours supplied; review and remote delivery remain outstanding. |
| Codex ([#26](https://github.com/aspyring/leave/issues/26)) | Checked official Mailpit and package sources when Context7 was unavailable, implemented the approved design, tested SMTP and recorded [agent evidence](./docs/evidence/Extensions.md#decision-email-verification). | Candidate review and actual hours remain separate. |
| Codex ([#47](https://github.com/aspyring/leave/issues/47)) | Implemented the approved read and dashboard, extended integration tests and ran isolated [browser and persistence checks](./docs/evidence/Extensions.md#manager-history-verification). Context7 was unavailable; existing project patterns were used. | Candidate review remains separate. |
| Codex ([#19](https://github.com/aspyring/leave/issues/19)) | Audited the merged screens, rendered design alternatives and implemented the approved changes. Context7 was unavailable; checked official shadcn and next-themes guidance, package metadata and installed source. | [Browser, database and build evidence](./docs/evidence/Accessibility.md#frontend-accessibility-verification) is agent-executed. Candidate review is outstanding. |
| Codex ([#19](https://github.com/aspyring/leave/issues/19) follow-up) | Applied the candidate's palette feedback, inspected the earlier picker and tested resolved CSS in Chromium. | [Contrast, screenshots and regression results](./docs/evidence/Accessibility.md#colour-and-calendar-follow-up). Candidate review remains separate. |
| Codex ([#19](https://github.com/aspyring/leave/issues/19) verification) | Compared existing browser evidence with delivered controls, reproduced and fixed [B27](#b27), and retained mutation and recovery checks. | [Final matrix and limitations](./docs/evidence/Accessibility.md#final-frontend-coverage-audit). The candidate accepted the appearance, not the agent's QA as personal testing. |
| Codex (report restructuring, 22 December 2026) | Reorganised the assessment and separated operational references and historical evidence. | Compared the registers with the previous revision and checked Markdown navigation. This does not constitute candidate self-review or a new application regression. |
