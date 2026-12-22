# Leave API

[Assessment report](../README.md) · Run commands from the repository root unless stated otherwise.

[Authentication](#authentication-api) · [Employee](#employee-requests-api) · [Manager](#manager-requests-api)

## Authentication API

The examples use the default local ports.

| Endpoint | Access and result |
|---|---|
| `POST /api/auth/login` | Guests submit `email` and `password` as JSON. CSRF checks still apply. Success returns public account details and sets the cookie. Invalid credentials produce a generic 401. |
| `GET /api/auth/me` | The API uses the verified account ID to read `id`, `displayName`, `email` and `role` from the database. It returns 401 if the session is missing or invalid, the account no longer exists or its role has changed. |
| `POST /api/auth/logout` | Authenticated and CSRF-protected. Deletes the matching cookie and returns 204. An expired session returns 401; the frontend clears its local state on 401, and does not treat a 403 or network failure as confirmed logout. |

**Access and identity.** The API protects endpoints by default. Login and the two health checks are public. Neither role inherits the other's permissions. The API uses signed claims rather than a role or account ID supplied by the client.

The API normalises the email address but preserves spaces in the password. It verifies the stored hash with `PasswordHasher` and upgrades supported older hashes after successful verification. Errors use ProblemDetails with a trace ID. Logs record outcomes rather than credentials or request bodies.

**Session lifetime.** The API signs the JWT using HS256 and sends it only in the host-only `leave_auth` cookie. The cookie uses HttpOnly, SameSite=Lax and Path=/api. The API rejects the token at its 60-minute expiry (`exp`) without a grace period. It does not accept a bearer token in a header. Responses use `Cache-Control: no-store` to prevent caching.

**Request checks, in order.** The browser calls the API directly with `credentials: "include"`. A trusted preflight does not require authentication. For unsafe methods, the API checks:

1. Does the request contain the exact configured `Origin` and `X-CSRF-Protection: 1`? A missing or invalid value returns 403.
2. If the endpoint is protected, is the session valid? Missing authentication returns 401.
3. Does the role permit the action? An insufficient role returns 403.

The local assessment profile allows loopback HTTP. The default policy requires HTTPS and Secure cookies. See [authentication risks](../README.md#k3).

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

## Employee requests API

[Issue #9](https://github.com/aspyring/leave/issues/9) uses the existing Employee policy and API-owned cookie. The employee ID comes from the validated JWT subject, never from request data.

| Endpoint | Success |
|---|---|
| `POST /api/employee/requests` | 201 with the saved request and a detail `Location` header |
| `GET /api/employee/requests` | 200 with only the signed-in employee's requests, newest first (ID breaks timestamp ties); `[]` if empty |
| `POST /api/employee/requests/{id}/cancel` | `{"reviewedVersion":1}` → 200 with the committed Cancelled request; use the version shown in the opened detail |
| `GET /api/employee/requests/{id}` | 200 for an owned request; the same 404 for a missing or foreign-owned ID |
| `GET /api/employee/balances?year=2027` | 200 with Annual and Sick allocations for the signed-in employee only, in that order. |
| `GET /api/employee/public-holidays?year=2027` | 200 with the [verified calendar](Public-holidays.md#mauritius-public-holidays) in ascending date order. Each item contains a date-only string, a name and a Boolean qualifier, for example `{"date":"2027-03-10","name":"Eid-Ul-Fitr","provisional":true}`. |

**Balance response.** For example, after reserving five Annual days:

```json
[
  {"leaveTypeCode":"Annual","calendarYear":2027,"allocatedDays":22,"remainingDays":17},
  {"leaveTypeCode":"Sick","calendarYear":2027,"allocatedDays":15,"remainingDays":15}
]
```

The server takes identity from the authenticated session, not an employee parameter. Missing, malformed or unsupported years return 400. An unauthenticated caller receives 401 and a manager receives 403. A read never creates an allocation. If a supported row is missing or inconsistent, the API returns a safe error rather than inventing a figure. The interface can retry the balance lookup without hiding request history.

Creation accepts `leaveTypeCode` (`Annual` or `Sick`), `startDate` and `endDate` (ISO `yyyy-MM-dd`), and an optional `dayPart`. Omitting it preserves `FullDay` for older clients. The only other values are `Morning` and `Afternoon`. Explicit nulls, numbers and unknown names return 400. For example:

```json
{"leaveTypeCode":"Annual","startDate":"2027-03-11","endDate":"2027-03-11","dayPart":"Morning"}
```

Leave request responses contain the request ID, type code, dates, day part, persisted duration/status, timestamps, version and any saved decision fields (`decidedById`, `decidedAt`, `rejectionReason`); they omit the employee ID and credentials.

**Cancellation ([#15](https://github.com/aspyring/leave/issues/15)).** Send only a positive integer `reviewedVersion`. Missing, malformed or extra fields return 400. The same cookie, CSRF, role and no-store rules apply. Missing and foreign IDs both return 404. A terminal state or changed version returns 409. [R19](../README.md#r19) and [D22](../README.md#d22) explicitly require a reviewed version for manager decisions; this endpoint uses the same precondition so confirmation cannot silently target changed Pending details. Never retry with a newer version automatically.

**Why cancellation waits.** The service locks the employee row identified by the JWT and checks the current role. Only after waiting does it load the request by owner and ID for EF Core to track. This separate query uses PostgreSQL's Read Committed isolation level: it sees changes committed before the query began.

Cancellation retains the original row and creation time. It increments the version once, updates `updatedAt` in UTC and leaves the manager, decision time and reason null. One database context saves and commits the change before reporting success. An early return ends the transaction without committing. A failed or suppressed update is not a 409 unless the state actually changed. Cancellation of a Pending request restores its stored duration in the same transaction ([R7](../README.md#r7)).

**Why submission uses the same lock.** Two simultaneous submissions could otherwise both see the dates as free. The API runs a parameterised `FOR UPDATE` on the employee's user row in a Read Committed transaction. A separate query after the lock sees the previous writer's committed changes. The API checks the account role, dates, periods, overlaps and available leave inside the transaction and returns 201 only after commit.

Pending and Approved requests block overlapping calendar dates across leave types, even a shared weekend date (409). Only opposite halves on one date are compatible ([D41](../README.md#d41)). Rejected and Cancelled requests do not. This change introduced neither schema changes nor automatic transaction retries.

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

## Manager requests API

[Issue #10](https://github.com/aspyring/leave/issues/10) implements the shared queue for **any** manager ([D3](../README.md#d3), [R1](../README.md#r1), [UC-08](../README.md#uc-08), [UC-09](../README.md#uc-09), [UC-10](../README.md#uc-10)). Use a separate manager cookie jar. As for submissions, POST requires the exact configured `Origin` and `X-CSRF-Protection: 1` before authentication. Invalid CSRF → 403; missing/expired session → 401; Employee → 403. Responses are no-store.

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

The result uses the employee request response shape. Every decision stores the manager ID from the validated subject, the same UTC instant for `decidedAt` and `updatedAt`, the reason only for rejection, and version + 1. The owner's existing list/detail reads return the saved outcome. [#16](https://github.com/aspyring/leave/issues/16) originally showed a temporary receipt. The manager now sees a short notification and can reopen the outcome in [Decision history](evidence/Extensions.md#manager-history-verification). See [both roles](evidence/Implementation.md#issue-16-decision-metadata-verification). [R14](../README.md#r14), [D39](../README.md#d39) and the existing database checks require persistence **with** the decision, not in a later write.

**Manual check:** Use the isolated setup above with distinct sessions. Submit as each employee, inspect both queue details as manager, then send the two different actions using the corresponding versions. Try a blank reason, a stale version, an employee decision and a repeat decision. Compare the saved fields in PostgreSQL with each owner's list/detail after fresh sign-in and again after a non-destructive restart. See [#10 evidence](evidence/Implementation.md#issue-10-manager-endpoint-verification).

## Proposed DTO boundaries

The following are illustrative contracts, not final API signatures. Never serialise `User.PasswordHash`, navigation graphs or internal token material in ordinary responses.

| DTO | Proposed fields and purpose |
|---|---|
| `SignInRequest` | Email and password; validate on server, never log credentials. |
| `CurrentUserResponse` | Id, display name, email, role; no password hash or JWT. JWT issuance remains inside ASP.NET Core; the JWT is sent only in the HttpOnly cookie, not in the JSON DTO. |
| `CreateLeaveRequest` / `EditLeaveRequest` | Leave type code, start date, end date and optional day part on creation. Editing is not implemented. Owner, calculated duration, state and timestamps are server-controlled. |
| `ApproveLeaveRequest` / `RejectLeaveRequest` | Reviewed version; rejection additionally requires non-blank reason. Manager identity and decision timestamp are server-controlled. |
| `CancelLeaveRequest` | Reviewed version only. Employee identity, status and UTC timestamp are server-controlled. |
| `LeaveRequestResponse` | Request id, type, dates, day part, duration, status, timestamps, final decision metadata and version. Manager-facing response may include employee identity; employee responses are restricted to owned requests. |
| `LeaveBalanceResponse` | Leave type, calendar year, allocated days and remaining days for the authenticated employee. |