# Codex Project Context — Leave Management

> **Purpose:** This file is the working handover for Codex and other AI coding assistants. Read it before making changes. It captures the Grubbs Co. take-home assessment, the decisions made in the planning conversation, the current README draft, and the working rules for collaborating with the candidate.
>
> **Status:** Written planning and system design are complete (D1–D49 confirmed; use case, ER, class and data flow models approved); implementation and verification remain open. This document is not proof that any feature has been implemented or tested. Verify the repository before making claims about its state.

## 1. Project at a glance

Build a leave-management application for the Grubbs Co. Product Full Stack Engineer take-home assessment.

The core workflow is:

1. An employee signs in and submits a leave request.
2. A manager signs in, reviews pending requests, and approves or rejects one.
3. The employee can later sign in and see the saved outcome.

Approval **and** rejection must both work end to end. The product should be coherent and reliable rather than feature-heavy. The assessment explicitly values product reasoning, a usable cross-role workflow, full-stack integration, access control, QA, traceability, and the ability to explain and change the code during an interview.

The submission window is seven calendar days from receipt. The candidate confirmed a flexible 24-hour planning budget ([D36](README.md#d36)), spread across that window. See the [phase allocation](README.md#planning-budget); record actual effort separately. This is not an assessment-imposed hours requirement.

## 2. Original assessment constraints (source of truth)

The assessment brief governs mandatory constraints. [README requirements](README.md#39-requirements) are the canonical planned product specification, including [functional requirements](README.md#functional-requirements), [non-functional requirements](README.md#non-functional-requirements), priorities, acceptance criteria and links to the [QA record](README.md#9-qa-record). This context summarises decisions and working practices; do not maintain a competing requirement list here.

The attached Grubbs Co. assessment brief requires:

- One GitHub repository.
- Separate `frontend/` and `backend/` directories, each with its own Dockerfile.
- A root `compose.yaml` running the frontend, backend API, and PostgreSQL.
- PostgreSQL persistence; browser or in-memory storage must not replace the database.
- Database migrations, repeatable sample data, and an example configuration file such as `.env.example`.
- Data must survive normal restarts. Destructive reset steps must be documented separately.
- Working authentication; seed at least two employees and one manager.
- Define, justify, enforce, and test backend access rules and separation between users. A demo identity selector is not authentication.
- A usable, visually considered interface with validation and feedback. Prioritise desktop readability and keyboard accessibility; a separate mobile experience is not required.
- A task tracker created before coding, with ordered tasks, outcomes, completion checks, and dependencies. Keep it updated during delivery.
- Track additional ideas and clearly mark whether each was implemented or remains an idea.
- Incremental commits with meaningful messages.
- At least one meaningful branch and pull request, with a description and validation evidence; self-review and merge it.
- Link tracker history or dated progress evidence from the README. A final checklist alone is insufficient.
- Manual QA across the full cross-role journey, alternatives, and failure paths, across frontend, API, and database. Use direct API checks where appropriate.
- The root `README.md` must contain the plan and decision log, framework choices, journey, rules, assumptions, QA record, defects/fixes/retests, limitations, links to supporting evidence, tracker history, and PR. **No separate reports.**
- README setup instructions must cover prerequisites/versions, cloning, environment configuration, Compose build/start, migrations, seed data, URLs, seeded credentials, stop/reset and test commands, automatic startup steps, and a clean-checkout verification.
- Record approximate effort and AI tools, what they contributed, and how results were checked. Full chat logs are not required.
- Deployment and automated tests are optional; executed manual QA is required.
- The company mentions Next.js/Django, but that stack is optional. PHP and PHP frameworks are prohibited.
- The candidate owns all decisions, code, and verification. AI use is allowed.

## 3. Confirmed technology choices

| Layer | Current decision | Notes |
|---|---|---|
| Backend API | ASP.NET Core 10 Web API (.NET 10 LTS, C# 14) | Chosen because the candidate already knows C# and wants to explain and modify the code confidently. |
| Frontend | Next.js 16.x with React 19.x (App Router; Node.js 24 LTS) | Use it as the frontend, not as a replacement for the separate backend API. |
| Database | PostgreSQL 18.x | Required by the assessment. |
| ORM / migrations | Entity Framework Core 10; Npgsql EF Core provider 10 | Fits the chosen .NET/PostgreSQL stack. Verify exact package/runtime versions when creating the project. |
| Authentication | JWT issued and validated by the backend API | Confirmed D11, D15–D17, D46–D48: API-managed HttpOnly cookie, one-hour JWT, no refresh token, ASP.NET Core `PasswordHasher<TUser>`. Logout clears the cookie; no server-side token revocation. |
| Local orchestration | Modern Docker Compose (v2 or v5) | Root `compose.yaml`; persistent named PostgreSQL volume. |
| UI styling | Tailwind CSS 4.x and compatible stable shadcn/ui components | Confirmed by the candidate (D13). |
| Frontend state | React state and Context only | Confirmed by the candidate (D14). Do not introduce TanStack Query or Redux without approval. Explicitly handle loading, errors and refresh after mutations. |
| Frontend language | Strict TypeScript | Confirmed [D25](README.md#d25); use explicit API contracts. |
| Backend architecture | Simple layered architecture | Confirmed [D26](README.md#d26); controllers, services, DTOs, entities, dependency injection and EF Core. |
| Automated API integration tests | xUnit, WebApplicationFactory, PostgreSQL Testcontainers | Confirmed [D33](README.md#d33); Should-have, with mandatory manual frontend QA. Verify package versions and Docker test access. |

[D24](README.md#d24) confirms the supported major versions. Pin compatible exact patch versions and Docker image tags during initialisation, commit applicable lockfiles and record tested versions in the setup guide. Do not use floating `latest` image tags. Verify with [QA41](README.md#qa41).

### Architecture boundary

- `backend/` owns business rules, authentication, authorization, validation, persistence, and API endpoints.
- `frontend/` is a Next.js UI that calls the separate backend API.
- Browser-side requests call ASP.NET Core directly with credentials included. No Next.js forwarding, BFF, reverse proxy, server-side authentication or database access. See [D46](README.md#d46)–[D49](README.md#d49).
- Enforce permissions in the backend even if the UI hides unavailable actions.
- ASP.NET Core owns JWT cookie issuance, validation and deletion, exact-origin credentialed CORS, and Origin/custom-header CSRF protection for unsafe requests including login/logout. Keep JWTs out of JavaScript. See [confirmed transport](README.md#trust-boundaries-and-authentication-transport). Do not store secrets in source control.
- Keep PostgreSQL as the durable source of truth.
- Controllers handle HTTP and DTOs; services own business rules and transaction coordination; EF Core handles persistence. Avoid extra architectural projects and generic repository abstractions unless justified. Verify boundaries in [QA42](README.md#qa42).

### Confirmed quality decisions

- [D27](README.md#d27): [NFR-11](README.md#nfr-11) is Should-have: warmed local Docker, 1,000 requests and 10 concurrent authenticated users; API p95 ≤ 500 ms, typical page loading ≤ 2 seconds, no unexpected server errors. Document machine, workload and measurement method; no production SLA. See [QA43](README.md#qa43).
- [D28](README.md#d28): [NFR-06](README.md#nfr-06) requires desktop-first desktop/tablet layouts, keyboard navigation, visible focus, associated labels, applicable WCAG 2.2 AA contrast, non-colour-only status, field-associated validation and dialog focus management. Do not claim full WCAG compliance. See [QA30](README.md#qa30) and [QA44](README.md#qa44).
- [D29](README.md#d29): [NFR-12](README.md#nfr-12) requires centralised exception handling, ProblemDetails, structured ILogger console logging and request correlation identifiers. Use appropriate 400, 401, 403, 404, 409 and 500 statuses. Log startup, migration/seed failure, authentication failure, submission, decision, conflict and unexpected exceptions without passwords, JWTs or sensitive leave reasons; do not expose stack traces to clients. Logs supplement persisted decision metadata. See [QA45](README.md#qa45).

### Still unresolved

Ask the candidate before locking in decisions that materially affect security or architecture:
- Implement and verify the [confirmed data flow transport, cookie configuration and CSRF mechanism](README.md#134-data-flow-diagram); D15–D17 and D46–D49 are confirmed. Exact API routes, configuration keys and port values remain implementation details.
- Verify and pin exact compatible patch versions and Docker image tags at initialisation; major versions are confirmed in D24.
- Authoritative source and verified dates for 2026 and 2027 for the seeded Mauritius holiday list.
- Demo emails and the local-only password configuration are documented in [Seeded test users](README.md#seeded-test-users). Authentication is still pending. Never use real credentials.

## 4. Product roles and access model

### Guest (unauthenticated user)
- Can open the login page and submit credentials (UC-01). No existing authenticated session is required.
- Valid credentials establish a session and determine the Employee or Manager dashboard from the stored role; invalid credentials leave the user unauthenticated.
- Cannot access protected pages or API resources.
- Guest is a use case actor representing the unauthenticated state, not a database role or seeded account. Only Employee and Manager are stored roles.
- Sign-out or session expiry returns the browser to the unauthenticated state. See [FR-01](README.md#fr-01), [QA6](README.md#qa6), [QA10](README.md#qa10) and [QA34](README.md#qa34).

### Employee
- Can sign out; protected employee capabilities require an authenticated Employee session.
- Can create leave requests.
- Can see their own requests and saved outcomes.
- Can cancel their own pending request.
- Can edit their own pending request (confirmed as a desired capability; its delivery priority is lower than balance and holiday handling).
- Cannot see another employee's requests.
- Cannot approve or reject requests.
- Cannot request leave as a manager.

### Manager
- Can sign out; protected manager capabilities require an authenticated Manager session.
- Can see a shared queue of pending requests.
- Can approve or reject pending requests.
- Must provide a non-empty reason when rejecting.
- Can see a history of decided requests (approved/rejected).
- Any manager can decide any pending request; there is no manager-to-team assignment in the current model.
- Managers do not submit leave requests.

### Planned navigation and feedback

- [D30](README.md#d30): role-specific employee and manager dashboards, shared layout, focused request forms/details. Use [planned journey](README.md#6-the-journey) and [QA46](README.md#qa46). Show balances, editing, half days and history only when delivered.
- [D31](README.md#d31): inline field validation, success toasts, persistent errors, and confirmation dialogs for approve/reject/cancel. Disable mutation controls while submitting; refresh data after success, retry only where safe, require fresh review after HTTP 409, and explain session expiry before returning to login. See [QA47](README.md#qa47).
- Employee-specific history for managers is a deferred idea, not the general manager decision history requirement FR-10. Do not implement it without explicit scope approval.

### Seed data
- At least two employees and one manager.
- Synthetic assessment-only accounts.
- Seed data must be repeatable and documented for reviewers.

## 5. Confirmed product rules and assumptions

These are proposals for this assessment, not statements of Grubbs Co. policy.

1. Two leave types: **annual leave** and **sick leave**, with separate balances per employee, leave type and calendar year.
2. The planning draft uses **22 annual leave days** and **15 sick leave days** for a full-time private-sector worker, based on the Mauritius Workers' Rights Act 2019 as amended. The candidate specifically wants this basis documented in the README.
   - Treat these figures as a project assumption pending verification against the Act's text and amendments. Do not present legal interpretation as legal advice.
   - Eligibility, accrual, part-time pro-rating, and carry-over are not modelled unless the candidate later decides otherwise.
3. Any manager may review and decide any pending request.
4. Only employees may submit requests; managers may only decide requests.
5. Rejection requires a non-empty reason.
6. Employees may cancel their own requests only while pending. A decided request cannot be cancelled.
7. Employees may edit their own requests only while pending. Revalidate the changed request and adjust any reserved balance correctly.
8. Requests starting in the past are blocked.
9. Inclusive calendar date ranges for the same employee are compared against other pending or approved requests across leave types ([D41](README.md#d41)); even intersections only on non-working dates conflict. Rejected and cancelled requests do not count as active overlaps.
10. Overlap checks must account for half-day periods: a morning and afternoon request on the same date do not overlap.
11. Weekends are excluded from leave-day calculations.
12. Mauritian public holidays are intended to be excluded too, using a seeded holiday list. Only dates within 2026 or 2027 are accepted when holiday support is delivered; outside those years, reject clearly rather than silently calculating an incorrect balance.
13. Half days are supported only for a single date, as either morning or afternoon. A multi-day request always covers whole days. A half day counts as 0.5 and balances must support half-day increments.
14. A request uses one leave type and is checked against that leave type's remaining balance for the request's calendar year.
15. Leave is reserved from the balance when the request is submitted. The reservation is restored if the request is rejected or cancelled. Requests exceeding the available balance are blocked.
16. The system records who decided a request and when.
17. Managers see pending requests and a history of decided requests.
18. The employee must be able to return later and see the saved decision.
19. Reject zero-working-day requests (D19).
20. Reject cross-calendar-year requests; if balances are delivered, seed independent allocations for 2026 and 2027 with no accrual or carry-over (D20). An edit moving a pending request to another year must transfer the reservation atomically, if editing and balances are delivered. If balances are delivered without holiday exclusion, requests without a seeded allocation must not silently create an allocation (see the README scope clarification).

See [D18–D20](README.md#4-decision-log), [FR-07](README.md#fr-07), [FR-08](README.md#fr-08) and [FR-09](README.md#fr-09). Existing priorities remain unchanged.

### Priority order captured in the conversation

The candidate ranked these from most to least important to retain if time becomes tight:

1. Leave balance.
2. Public-holiday exclusion.
3. Editing pending requests.
4. Half days.

The candidate separately identified these as non-negotiable must-haves:
- Record who decided and when.
- Cancel a pending request.
- Count working days excluding weekends.

The end-to-end employee → manager → employee workflow, authentication, backend access rules, Docker startup, PostgreSQL persistence, and required assessment evidence are also core assessment requirements and must not be sacrificed.

The updated [README requirements](README.md#39-requirements) preserve this ordering. General manager decision history remains Should. Email notifications and manager viewing the leave history of a selected employee are [future ideas](README.md#future-ideas) only; proposed search/filter options are not committed. Do not promote optional scope to Must or implement deferred features without recording the scope decision.

## 6. Request lifecycle and important invariants

The following lifecycle is implied by the agreed behaviour. Confirm or refine the exact status names with the candidate if implementation details require it.

- A newly submitted request is `Pending`.
- A manager can transition a pending request to `Approved` or `Rejected`.
- An employee can transition their own pending request to `Cancelled`.
- A pending request may be edited by its owner.
- Approved, rejected, and cancelled requests are terminal for the current scope.
- A request must not be decided twice. Concurrent manager decisions must not both succeed.
- Rejection must include a reason.
- Decision metadata must include the deciding manager and timestamp.
- A balance reservation must be applied atomically with request creation/edit/cancel/decision so concurrent submissions cannot overspend or corrupt balances.
- Balance restoration must happen exactly once on rejection/cancellation.
- All date/day-count and overlap rules must be enforced by the backend, not just the browser.
- [D21](README.md#d21): all leave mutations acquire the same employee-level PostgreSQL row lock inside a transaction before checking overlaps, balances or state; re-read authoritative data after acquiring the lock. Commit all changes together or roll back.
- [D22](README.md#d22): increment the request version on each successful mutation. Manager decisions include the reviewed version; stale versions return HTTP 409 with no changes and require a fresh review.
- [D23](README.md#d23): use C# `DateOnly` and PostgreSQL `date` for leave/holiday dates, UTC timestamps, and `Indian/Mauritius` for business-date validation and timestamp display.
- Explain locking, transaction boundaries and version handling in code and tests.

Do not assume the exact database schema or endpoint design is already approved. Derive it from the diagrams and rules, then document material design decisions.

## 7. Diagrams to create before data model/API implementation

The candidate requested removal of the standalone state diagram on 2026-12-17. Four design diagrams remain; this reduces documentation scope only, not the request lifecycle rules in [section 6](#6-request-lifecycle-and-important-invariants). The [README system design](README.md#13-system-design) is the canonical diagram location.

| Order | Diagram | Purpose | Status |
|---|---|---|---|
| 1 | Use case (functional) | Actors, user goals and access boundaries | Reviewed; see [README](README.md#131-use-case-diagram) |
| 2 | ER (data) | Database entities, keys and relationships; drives migrations | Approved design choices; see [README](README.md#132-entity-relationship-diagram) |
| 3 | Class (design) | Main backend classes, relationships and responsibilities | Approved boundaries; see [README](README.md#133-class-diagram) |
| 4 | Data flow (functional) | Flow through frontend, API and database | Approved in [README](README.md#134-data-flow-diagram) |

The use case draft uses Mermaid as a UML-style approximation, with actors outside the system boundary and undirected associations. Refer to [UC-01–UC-11 traceability](README.md#use-case-traceability) when designing authorization, API contracts and screens. Do not interpret actor associations as a sequence of screens. Guest is associated only with UC-01 (sign in); authenticated Employee and Manager share UC-02 (sign out) and have their own protected use cases. A valid authenticated session is a precondition for protected goals, while sign-in itself is public. Guest is not a stored role. Automatic validation, holiday calculations and balance updates are internal behaviour. Optional use cases retain their existing priority, and half days are a conditional option within submission/editing. Neither future idea is part of the diagram or committed scope.

The [ER model](README.md#132-entity-relationship-diagram) records the candidate-approved design choices in [D37](README.md#d37)–[D41](README.md#d41): generated bigint account/request IDs, email login, separate leave-type reference table, final decision metadata directly on the request, stored allocated/remaining days, and inclusive calendar-range overlap checks (including intersections only on non-working days). Preserve the opposite single-day half exception when FR-12 is delivered. The model includes `users`, `leave_types`, `leave_requests`, and optional `leave_balances` (FR-08) and `public_holidays` (FR-09). Canonical unique email, fixed roles, stable type codes, composite employee/type/year balance key, decimal durations and UTC timestamps remain the mapping baseline. No separate decision/audit/session/team tables. All mutations share the employee row lock; enforce roles and ownership, lifecycle and overlap checks after locking; maintain the optional balance invariant atomically. Use real PostgreSQL to verify migrations and constraints. Exact mappings and SQL are not yet implemented.

The approved [class model](README.md#133-class-diagram) follows D26 and [D42](README.md#d42)–[D45](README.md#d45): `AuthController`, `EmployeeLeaveController`, `ManagerLeaveController`; `AuthService`, `JwtTokenService`, a shared `LeaveRequestService`, a pure `LeaveCalculator`, and conditional `LeaveBalanceService`; `AppDbContext` maps the five ER entities (optional tables only if delivered). Use framework PasswordHasher, TimeProvider, authentication/authorization middleware, ProblemDetails and ILogger. The request service owns the transaction and employee row lock for every leave mutation; the optional balance helper shares the same scoped DbContext and transaction, with no independent commit. Re-read authoritative state after locking; increment request version after a successful mutation and reject stale manager decisions with 409. Keep EF entities separate from DTOs; do not expose password hashes, and derive employee/manager identity from validated claims, not client input. The controller/service split, pure calculator, conditional shared-transaction balance helper and direct EF Core access are confirmed. Exact class/DTO names, operation signatures and routes remain implementation details. The confirmed DFD assigns cookie management, CORS and CSRF checks to ASP.NET Core.

The approved [data flow diagram](README.md#134-data-flow-diagram) includes context, level 1 logical flows and technical trust boundaries. [D46](README.md#d46)–[D49](README.md#d49) confirm direct browser-to-ASP.NET Core calls with `credentials: "include"`, no forwarding layer, BFF or reverse proxy. Configure exact trusted frontend Origin for credentialed CORS; allow required methods/headers and unauthenticated OPTIONS preflight. ASP.NET Core issues, validates and deletes the host-only HttpOnly JWT cookie (SameSite=Lax, Path=/api, one-hour maximum, Secure over HTTPS with explicit local HTTP exception only). Use the same hostname and scheme on both browser-facing URLs; cookies are not port-isolated. Require exact configured Origin and custom header for unsafe requests including login/logout; reject missing/null/mismatched values with 403 before mutation. No business mutations on GET/HEAD. For direct API QA use a cookie jar and the required Origin/header, not a separate token-returning login endpoint or a CSRF bypass. Never expose JWT in JSON/storage/React state, URLs or logs. Use no-store for authenticated responses; bootstrap safe current-user data in React Context; handle 401 and 403 distinctly. Publish frontend and API loopback-only (proposed ports 3000 and 8080), PostgreSQL internal with no host port. Exact implementation and port values remain to be verified. See [QA34](README.md#qa34), [QA35](README.md#qa35) and [QA42](README.md#qa42).

Keep all four diagrams small, readable, embedded in the root README where practical, and consistent with the agreed rules. Do not recreate the state diagram unless explicitly requested. Preserve Pending, Approved, Rejected and Cancelled transitions and all integrity and QA requirements. Verify diagrams against actual migrations, API and shipped behaviour before submission; update them if optional scope changes. Do not claim design approval or runtime validation without evidence.

## 8. Expected repository shape

This is a target structure, not a claim that the repository already has these files. Inspect the actual repository first and preserve existing work.

```text
/
├── frontend/
│   ├── Dockerfile
│   └── ... Next.js application
├── backend/
│   ├── Dockerfile
│   └── ... ASP.NET Core Web API
├── docs/
│   └── evidence/
│       ├── github-project-initial.png
│       ├── github-project-progress.png
│       └── ...
├── compose.yaml
├── .env.example
├── README.md
└── CODEX_CONTEXT.md
```

The README must remain the single reviewer-facing report. GitHub Issues/Projects are used for task tracking; the README links to the board, dated evidence, commit history, and pull request. Do not create a separate project report that duplicates README content.

## 9. README expectations

The current README draft has these sections. Preserve its overall structure unless the candidate asks to change it:

1. Product summary.
2. Setup guide.
3. Plan:
   - Journey map.
   - Open questions and answers.
   - Assumptions.
   - Proposed rules.
   - Priorities.
   - Risks.
   - [Verification plan](README.md#37-verification-plan), including the [Definition of Done](README.md#definition-of-done).
   - Changes to the plan.
   - [Requirements](README.md#39-requirements): functional and non-functional requirements with stable IDs, acceptance criteria and QA links.
4. Decision log.
5. Framework and technology choices.
6. The journey (employee, manager, screens).
7. Rules and assumptions actually shipped, mapped to QA IDs.
8. Task tracking and evidence (GitHub Project, dated snapshots, PR, commit history).
9. QA record.
10. Defects, fixes and retests.
11. Status and limitations.
12. Effort and AI record.
13. [System design](README.md#13-system-design), including the [use case diagram](README.md#131-use-case-diagram) the [ER diagram](README.md#132-entity-relationship-diagram), the [class diagram](README.md#133-class-diagram) and the [data flow diagram](README.md#134-data-flow-diagram).

Important documentation rules:
- Keep the initial plan as it was before coding; record later changes separately.
- Keep the decision log current. Record rationale, alternatives, user impact, and verification.
- Distinguish proposed rules from rules actually implemented.
- Never mark a test as passed unless it was actually run and observed.
- Use honest statuses such as working, verified, incomplete, and untested.
- Link evidence stored in the repository (for example under `docs/evidence/`).
- Record approximate time from the candidate's clock-in/clock-out CSV when provided. Include learning time. Do not invent hours.
- Record AI tools, what they contributed, and how the candidate verified the result. Full chat logs are not needed.
- Remove guidance comments and resolve TODOs before final submission.
- Do not put real credentials, secrets, or personal data in the public repository.

## 10. GitHub Issues / Projects and delivery workflow

The candidate intends to use GitHub Issues/Projects for tasks, not a separate task list in Word.

Each issue should contain:
- **Outcome**
- **Completion check**
- **Depends on**

Reference relevant FR/NFR and QA IDs; apply [D35](README.md#d35) and the [task-level Definition of Done](README.md#definition-of-done) before marking work Done. Record the evidence or explain inapplicable checks.

Board states should represent planned, in-progress, and done work (or match the board's actual configured labels/statuses). Extra ideas should be clearly labelled as ideas and marked implemented or not implemented.

[D32](README.md#d32): use the expanded [risk register](README.md#36-risks) to deliver a reliable Must-have cross-role workflow before optional features. Track risks as work progresses. Add separate backlog issues for IDEA-01 and IDEA-02 with `idea` and `not-implemented` labels; add actual issue links when created. The candidate reports the GitHub Project and issues are created; verify links and individual backlog items before making more specific claims.

Important sequence:
1. Review the consolidated written plan (D1–D36 confirmed) and inspect the repository to establish current state. Do not redo confirmed planning decisions.
2. Capture the initial GitHub Project board as dated evidence before feature coding.
3. Commit the initial plan before the first feature commit.
4. Use all four approved design models before schema/API implementation; do not reintroduce a forwarding layer.
5. Build the repository skeleton and get Docker Compose + PostgreSQL running.
6. Build the data model, migrations, repeatable seed data, authentication, and API access rules.
7. Test high-risk access rules directly against the API as they are built.
8. Build the Next.js screens and connect them to the API.
9. Complete the agreed leave rules and edge cases.
10. Complete incremental manual QA and a final regression pass; run the planned high-risk automated API tests if delivered, add evidence, record defects, fix and retest.
11. Finish README, verify diagrams against the final implementation, and test from a clean clone.
12. Check [submission readiness](README.md#submission-readiness), disclose remaining limitations and submit the public repository link through the assessment channel.

Throughout:
- Commit incrementally with meaningful messages.
- Keep the task board updated.
- Take dated progress snapshots (initial, mid-delivery, final).
- Complete at least one meaningful branch/PR with validation evidence, self-review, and merge.
- Keep a rough time log while working. Use the [24-hour planning budget](README.md#planning-budget) as a flexible allocation, not actual effort; reserve time for QA and handover. If needed, defer optional features explicitly rather than skipping mandatory verification.

## 11. QA scenarios to cover

Use the canonical [QA record](README.md#9-qa-record), QA1–QA47, and its links from the requirements. The following is a coverage reminder, not a separate matrix. Test core requirements first; scenarios for optional features apply only when delivered. Include:

- Employee creates a valid request; it is saved and appears in their list.
- Manager approves a pending request; the saved outcome appears to the employee after a later sign-in.
- Manager rejects a pending request with a reason; the saved reason and outcome are visible to the employee.
- Rejection without a reason is blocked by the API.
- Employee cannot approve/reject, including via direct API call.
- Employee cannot read another employee's request, including via direct API call.
- Guests can open login and submit credentials without a session; invalid credentials leave the user unauthenticated. Anonymous access to protected pages and API endpoints is rejected; verify logout and expiry return the browser to login ([QA6](README.md#qa6), [QA10](README.md#qa10), [QA34](README.md#qa34)).
- Invalid/missing fields and backwards date ranges are rejected.
- A request starting in the past is rejected.
- Duplicate/overlapping pending or approved requests are rejected, including half-day overlap cases.
- A second manager decision on an already-decided request is rejected.
- A manager can see the shared pending queue and decided history.
- Employee can cancel a pending request; cannot cancel a decided request; balance is restored exactly once.
- Employee can edit own pending request; cannot edit another user's or a decided request; balance reservation is adjusted correctly.
- Balance reservation occurs on submission; over-balance requests are blocked; rejection/cancellation restores balance.
- Weekend and public-holiday calculations are correct.
- Half-day requests count as 0.5 and only apply to a single date with morning/afternoon selection.
- Requests outside seeded holiday years are rejected with a clear message (QA22).
- Zero-working-day and cross-year requests are rejected (QA36–QA37).
- Yearly allocations remain independent, including atomic reservation transfers if editing is delivered (QA38).
- Decision metadata (decided by/at) is persisted.
- PostgreSQL data survives normal container restarts.
- Clean-clone setup instructions work as written.

For direct API tests, use a cookie jar and the configured trusted Origin/custom header on unsafe requests. Verify CORS preflight, cookie policy and expiry, CSRF failures and direct browser transport in [QA34](README.md#qa34) and [QA35](README.md#qa35). Verify loopback-only host exposure and private database in [QA26](README.md#qa26).

Cover [QA39](README.md#qa39) for concurrent overlaps across leave types and [QA40](README.md#qa40) for Mauritius midnight and UTC persistence. Verify stale decisions return HTTP 409 ([QA24](README.md#qa24), [QA29](README.md#qa29)).

Verify [QA43](README.md#qa43)–[QA45](README.md#qa45) for performance, selected accessibility criteria and safe error handling/logging. Performance is Should-have; do not sacrifice mandatory QA.

Cover [QA46](README.md#qa46) for role-specific navigation and [QA47](README.md#qa47) for action feedback, confirmations and failure recovery.

### Confirmed testing and completion approach

- [D33](README.md#d33): implement high-risk API integration tests as Should-have, using xUnit, ASP.NET Core `WebApplicationFactory` and real PostgreSQL Testcontainers. Use isolated disposable databases, migrations and controlled fixtures/clocks. Never run destructive test resets against the development database; do not substitute an in-memory provider for row-lock and transaction testing. Prioritise authorization, ownership, validation, transitions, concurrency, working-day calculations and optional rules when delivered. Follow the [coverage table](README.md#automated-api-integration-tests) and record actual results in [QA33](README.md#qa33). No mandatory Playwright/Vitest suite or arbitrary coverage percentage.
- [D34](README.md#d34): manual frontend, direct API and PostgreSQL checks are mandatory; execute incrementally and run final regression. Inspect persisted data, not just rendered screens. Use the [manual verification plan](README.md#manual-verification-and-regression); record commands, environment, commit, test data, actual results and sanitised evidence. Tools listed in the README are proposals until selected/used. Mark Pass only when observed, Fail when observed behaviour differs, and Not tested when unexecuted. For deferred scope explain omissions and distinguish optional from mandatory sub-checks.
- [D35](README.md#d35): apply the task-level [Definition of Done](README.md#definition-of-done) and assessment-level [submission readiness checklist](README.md#submission-readiness). Verify the mandatory manual journey even if automated tests pass; do not claim unexecuted tests or unverified implementation are complete.
- [D36](README.md#d36): follow the flexible [planning budget](README.md#planning-budget) while logging actual effort separately; protect mandatory delivery and QA.

## 12. Collaboration instructions for Codex

### Start every session by orienting yourself
1. Read this file and the root README, especially [requirements](README.md#39-requirements), [priorities](README.md#35-priorities) and [QA record](README.md#9-qa-record).
2. Inspect the actual repository tree, current branch, Git status, recent commits, and existing issues/PR references if available.
3. Identify what is already implemented versus only planned. Do not assume prior AI claims about generated files or scripts are true.
4. Summarise the current state briefly and propose the smallest next useful step.

### How to make changes
- Work incrementally and keep changes focused.
- Prefer understandable, conventional code over clever abstractions.
- Explain architectural and security-sensitive choices in plain language.
- Keep the frontend/API boundary clear.
- Enforce authorization and business rules in the API.
- Map each implementation task to its README FR/NFR IDs, acceptance criteria and QA IDs; add or update the applicable high-risk automated tests when that Should-have testing scope is delivered, and execute required manual QA regardless.
- Keep IDs stable. When scope changes, update the README requirements, plan changes, decision log, QA record and limitations together; update this context only where its summary is affected.
- Validate internal and cross-file Markdown links after changes. Never fabricate repository URLs or evidence.
- For unimplemented optional features, record the deferral rather than treating their acceptance criteria as passed.
- Keep migrations and seed data repeatable.
- Preserve data on normal restarts.
- Never commit secrets, real credentials, or personal data.
- Do not claim tests, builds, Docker startup, clean-checkout verification, or PR validation passed unless you actually ran them and saw the result.
- If a command cannot be run in the current environment, say so and provide the exact command for the candidate to run.
- Do not silently change confirmed requirements. If requirements conflict, explain the conflict and ask one focused question.
- If a material decision is not settled, present a recommendation with trade-offs and ask the candidate before treating it as final.
- When implementing a feature, report: files changed, behaviour added, tests run and results, remaining gaps, and the next recommended task.

### How to collaborate on the README plan
The candidate explicitly asked for a question-led process: ask them questions so they can state what they want, then update the appropriate README section with their answers.

Therefore:
- Do not invent the candidate's preferences or fill open questions with arbitrary defaults.
- Ask a small number of focused questions at a time (usually 1–3).
- After answers, update the relevant section of `README.md`, keeping the candidate's meaning and wording where practical.
- Update the decision log when an answer creates a material decision.
- Clearly distinguish candidate-confirmed answers from recommendations or unresolved assumptions.
- Do not repeatedly ask questions already answered in this file or README. Check both first.

### Coding ownership / interview readiness
The candidate must be able to explain and make a small change to the code during the interview. Avoid opaque code generation. Explain unfamiliar code and important flows, and offer a short walkthrough when introducing a substantial pattern. Do not optimise only for speed at the expense of the candidate's understanding.

## 13. Current known open items

Treat these as open unless the repository or a later candidate instruction resolves them:

- The README requirements now reflect the agreed feature priorities; confirm any new proposed clarifications in [scope boundaries and open decisions](README.md#scope-boundaries-and-open-decisions).
- Written planning is complete (D1–D36). Review the consolidated baseline, capture the initial task board, and commit the plan before feature coding. System design is also complete (D37–D49). Proceed with repository initialisation and implementation-specific details.
- Implement and verify the confirmed [DFD transport and CSRF design](README.md#134-data-flow-diagram); authentication choices D15–D17 and D46–D49 are confirmed.
- Verify the official holiday dates and source for 2026 and 2027 (years confirmed in D18).
- Verify the statutory leave figures against the actual legislation and amendments before making a definitive citation in the README.
- ER choices D37–D41 and class boundaries D42–D45 are confirmed. Data flow and security choices D46–D49 are confirmed; ensure all four diagrams agree with the actual schema, transport and lifecycle rules.
- Verify and pin exact package/runtime patch versions, record Docker prerequisites, and execute QA41–QA42; D24–D26 are confirmed.
- Execute QA43–QA45 for the confirmed quality decisions D27–D29; select exact workload and measurement tools during QA.
- The candidate reports that the GitHub Project and issues are created. Verify links, backlog items IDEA-01 and IDEA-02, and initial planning evidence; maintain the board and create the required PR during delivery.
- Execute QA46–QA47 and reconcile the planned journey with actual delivered screens.
- Verify exact xUnit, WebApplicationFactory and Testcontainers versions and test commands when initialising the test project; execute QA33 if delivered. Run mandatory incremental manual QA and final regression, apply the Definition of Done and complete the submission checklist. None of these execution steps is yet verified.
- Add the clock-in/clock-out CSV when available, calculate effort from its actual entries, and check it contains nothing inappropriate for a public repository before committing it.
- Verify every setup and QA claim on the actual implementation.

## 14. How to use this file

Give Codex this file as context at the start of a coding session. A useful first prompt is:

> Read `CODEX_CONTEXT.md` and `README.md`. Inspect the repository and Git state before changing anything. Tell me what is already implemented, what is still only planned, and recommend the next smallest task in dependency order. Do not modify files until you have reported the current state and any important conflicts or unresolved decisions.

For a later implementation task, name the relevant GitHub issue and ask Codex to implement only that scope, update tests and README where appropriate, and report exactly what it verified.
