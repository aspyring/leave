# Accessibility and frontend coverage audit

[Assessment report](../../README.md) · Run commands from the repository root unless stated otherwise.

**Reading the earlier evidence.** The following sections describe individual implementation stages. Their exclusions and outstanding actions refer to the revision tested. They are not additional candidate sign-offs, and their test counts are not cumulative.

## Frontend accessibility verification

**22 December 2026, Mauritius.** For [#19](https://github.com/aspyring/leave/issues/19), the agent started from [the merged history revision](https://github.com/aspyring/leave/commit/a4c4ee8). The original completion check is that loading, empty, error and success states exist and every control is usable by keyboard. These are selected checks under [NFR-06](../../README.md#nfr-06), not certification of WCAG conformance.

The original audit labels map to [A01 — validation](../../README.md#b17), [A02 — retry focus](../../README.md#b18), [A03 — filter retention](../../README.md#b19), [A04 — input boundaries](../../README.md#b20) and [A05 — destructive contrast](../../README.md#b21). Live testing also found [calendar labelling](../../README.md#b22), [authentication focus](../../README.md#b23) and [session headings](../../README.md#b24). Each record below includes the reproduction, cause, correction and observed retest.

The compact header keeps the theme available before and after authentication. The [theme selector](../../frontend/src/components/theme-picker.tsx) waits for hydration before reporting the saved choice. The [root layout](../../frontend/src/app/layout.tsx) allows the theme script to change the root class and colour scheme before React takes over. System follows the operating system; explicit preferences survive navigation, reload and sign-out/in. No session data goes into theme storage. The dependency supports the installed React 19 line ([D61](../../README.md#d61)).

The [shared list](../../frontend/src/components/request-list.tsx) keeps each row a single keyboard stop. The employee status filter does not change the balance year or make another request. The manager queue is oldest first. History is newest first and its details have no decision controls ([D60](../../README.md#d60), [D62](../../README.md#d62)). Refresh replaces the snapshot, not the filter. The [availability hooks](../../frontend/src/components/use-availability.ts) distinguish missing data from a free period. Saved durations are displayed without recalculating them against today's holidays.

### Colour and calendar follow-up

**22 December 2026, after candidate review.** The application retained its layout and [theme architecture](../../README.md#d61). Shared [colour tokens](../../frontend/src/app/globals.css) now separate Zinc supporting text from stronger dates and durations. Indigo highlights availability, active navigation, filters and selection. The [same status component](../../frontend/src/components/request-details.tsx) pairs each outcome with a distinct surface and a text label, including in read-only history.

Comparison with the earlier calendar showed that [explicit dismissal](https://github.com/aspyring/leave/commit/f579ef4) had not been reverted. The legend had retained much of its original wording. The shared button and calendar styles did, however, override the intended selection colours ([B25](../../README.md#b25)). The picker now distinguishes a holiday diamond, a provisional asterisk, dotted weekends, crossed-out dates and occupied periods. The summary names the booked half. A list of holidays follows the compact legend.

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

For [QA44](../../README.md#qa44), the first expanded fixture exposed four name mismatches for a partially occupied day ([B26](../../README.md#b26)). After correction, `node frontend/accessibility.mjs` completed 48 scans with zero violations and 288 width checks without overflow. The script turns off touch emulation for the mouse hover test, verifies that the hover media query matches, then restores touch. Separate probes verified both complementary half-day choices, the provisional March holiday and an empty June holiday list. Date selection and Use this day left the picker open; Done and Escape dismissed it. The initial April empty-month probe used the wrong fixture: 7 April is Ougadi.

The isolated `colour19` project used fresh credentials and volumes. SQL showed two Pending, two Approved, one Rejected and one Cancelled request; Mailpit contained three messages. A deliberately held and aborted submission allowed the agent to measure the disabled button without creating a request. In `frontend`, `node --test *.test.mjs` passed 43 tests with no failures or skips before and after the change. `npm run lint -- --max-warnings 0`, `npm run typecheck`, `npm run build` and the Compose build passed. The earlier backend and real zoom results below are historical, not repeated for this visual increment. Browser coverage remains subject to [K9](../../README.md#k9).

| Current screen | Light | Dark |
|---|---|---|
| Sign in | [Light](ui19-colour/light-login.png) | [Dark](ui19-colour/dark-login.png) |
| My requests | [Light](ui19-colour/light-employee.png) | [Dark](ui19-colour/dark-employee.png) |
| New request | [Light](ui19-colour/light-form.png) | [Dark](ui19-colour/dark-form.png) |
| Full-day range | [Light](ui19-colour/light-full.png) | [Dark](ui19-colour/dark-full.png) |
| Half day | [Light](ui19-colour/light-half.png) | [Dark](ui19-colour/dark-half.png) |
| Employee details | [Light](ui19-colour/light-details.png) | [Dark](ui19-colour/dark-details.png) |
| Cancellation | [Light](ui19-colour/light-cancel.png) | [Dark](ui19-colour/dark-cancel.png) |
| Pending queue | [Light](ui19-colour/light-queue.png) | [Dark](ui19-colour/dark-queue.png) |
| Decision history | [Light](ui19-colour/light-history.png) | [Dark](ui19-colour/dark-history.png) |
| Historical details | [Light](ui19-colour/light-decision.png) | [Dark](ui19-colour/dark-decision.png) |
| Review | [Light](ui19-colour/light-review.png) | [Dark](ui19-colour/dark-review.png) |
| Approval | [Light](ui19-colour/light-approve.png) | [Dark](ui19-colour/dark-approve.png) |
| Rejection | [Light](ui19-colour/light-reject.png) | [Dark](ui19-colour/dark-reject.png) |
| Partially occupied day | [Light](ui19-colour/light-occupied.png) | [Dark](ui19-colour/dark-occupied.png) |

### Browser evidence

The following original redesign captures are retained for comparison with the [current screens](#colour-and-calendar-follow-up). The three earlier captures predate the theme selector. These are real application screens with synthetic accounts.

| Screen | Before | Light | Dark |
|---|---|---|---|
| Sign in | — | [Light](ui19/light-login.png) | [Dark](ui19/dark-login.png) |
| My requests | [Original](ui19/before-employee.png) | [Light](ui19/light-employee.png) | [Dark](ui19/dark-employee.png) |
| New request | — | [Light](ui19/light-form.png) | [Dark](ui19/dark-form.png) |
| Full-day range | — | [Light](ui19/light-full.png) | [Dark](ui19/dark-full.png) |
| Half day | — | [Light](ui19/light-half.png) | [Dark](ui19/dark-half.png) |
| Employee details | — | [Light](ui19/light-details.png) | [Dark](ui19/dark-details.png) |
| Cancellation | — | [Light](ui19/light-cancel.png) | [Dark](ui19/dark-cancel.png) |
| Pending queue | [Original](ui19/before-manager.png) | [Light](ui19/light-queue.png) | [Dark](ui19/dark-queue.png) |
| Decision history | [Original](ui19/before-history.png) | [Light](ui19/light-history.png) | [Dark](ui19/dark-history.png) |
| Historical details | — | [Light](ui19/light-decision.png) | [Dark](ui19/dark-decision.png) |
| Review | — | [Light](ui19/light-review.png) | [Dark](ui19/dark-review.png) |
| Approval | — | [Light](ui19/light-approve.png) | [Dark](ui19/dark-approve.png) |
| Rejection | — | [Light](ui19/light-reject.png) | [Dark](ui19/dark-reject.png) |

### Results and limits

The agent used separate Chromium contexts for the two roles against Compose project `ui19dec22`. It used independent credentials and project-specific PostgreSQL and Mailpit volumes. The frontend, API and inbox were on loopback ports 13191, 18191 and 18192 respectively. The database had no published port.

| Check | Observed result |
|---|---|
| Automated accessibility and layout | Playwright 1.66.1 and axe-core 4.14.1 ran 24 states per theme. All **48 scans** completed without reported violations or rule exclusions. Each state also passed horizontal overflow checks at 320, 390, 768, 1,024, 1,280 and 1,440 CSS pixels. These checks cover the document and key containers, not every possible data length. |
| Browser zoom | Separately, a temporary Chromium extension set actual tab zoom to 200%. The viewport changed from 1,424 to 712 CSS pixels and the device pixel ratio from 1 to 2. Sign-in, both dashboards, the date picker and rejection dialog fit horizontally. The shorter overlays scrolled vertically and keyboard focus reached Done and Confirm rejection within the viewport. |
| Theme and authentication | Changing the emulated OS preference from light to dark and back changed System mode. Explicit choices survived reload, navigation and signing out and back in. No hydration error was observed. Tab, Enter and Space exercised password visibility, sign-in, sign-out and retry. Injected session errors hid protected views; a 401 returned focus to sign-in. |
| Employee and calendar | Keyboard checks covered year and status selection, empty filters, opening details, cancellation, date selection, period arrows, cleared dates, availability and holiday retries. Selecting a start, end or single date kept the picker open. Mouse, keyboard and touch emulation worked. A booked morning still allowed the afternoon. Done and Escape returned focus to the trigger. |
| Manager | Tab and Shift+Tab reached both views, the outcome selector, rows and actions. Approval and cancellation started on the safe action; rejection started on the reason. Reverse Tab wrapped within the dialogs. Blank or server-rejected reasons returned focus to the field. Escape restored the trigger. The selected outcome survived refresh and return from read-only details. |
| Feedback and recovery | Held reads exposed loading states. Injected empty lists, 503s, malformed responses and failed retries showed distinct guidance. An intercepted submission with an aborted response left focus on the uncertainty warning, disabled further submissions and produced only one outgoing attempt under repeated Enter. A confirmed approval and a subsequent queue-read failure remained distinct. |
| Contrast | From rendered colours, light/dark filter text measured 17.72:1 / 16.97:1, input borders 4.83:1 / 6.91:1 and focus outlines 7.90:1 / 8.89:1. Approval text measured 7.90:1 / 9.98:1 normally and 9.93:1 / 13.34:1 on hover. Rejection trigger hover measured 5.89:1 / 7.85:1. See [B21](../../README.md#b21) for the destructive confirmation. |

**Focus guards.** The exploratory harness flagged `aria-hidden-focus` on Base UI's invisible popover guards. Inspection of the installed guard and trigger handlers showed that they forward focus across the portal. In both themes, reverse Tab reached the month controls; forward Tab traversed the grid, Clear dates and Done, then reached Refresh availability without stopping on a guard. The production scans did not reproduce the warning. No generated guard was removed and no axe rule was disabled. This is not a claim about every browser or screen reader.

**Business regression.** The agent created three full-day requests for Employee 1 and complementary half days plus a Sick request for Employee 2. Cancelling the Sick request made the manager's open approval stale (409). A rejection committed before its response was deliberately dropped. Both roles could read the saved reason. Anonymous history returned 401, wrong-role reads and a missing CSRF header returned 403, and a foreign employee detail returned 404. These checks address [K3](../../README.md#k3), [K4](../../README.md#k4), [K5](../../README.md#k5) and [QA12](../../README.md#qa12).

Independent SQL showed two Approved, two Rejected, one Pending and one Cancelled request. Annual availability for 2027 was 20 and 21.5 days respectively; both Sick balances were 15. Only decisions had manager metadata. All six request projections, all eight balance rows and the Mailpit count of four matched after restart and again after forced container recreation with volumes retained. This verifies the sample, not guaranteed email delivery ([K12](../../README.md#k12)). After checking project labels and resource names, the agent removed the four isolated containers, their network, the two test volumes and the project-built images. The development database and inbox were not used.

**Regression commands.** Both locked restores and the EF model check in [Tests](../../README.md#tests) passed. `dotnet build backend.tests -c Release --no-restore -p:GenerateDocumentationFile=true` had no warnings or errors. `dotnet test backend.tests --no-restore --no-build -c Release` passed 248 tests both before and after. In the frontend, `npm ci --no-audit --prefer-offline`, `node --test *.test.mjs` (41 before, 43 after), `npm run lint -- --max-warnings 0`, `npm run typecheck` and `npm run build` passed. Neither suite had failures or skips. Both production images built. The existing ESLint 9 deprecation warning was not a lint failure.

### Running the accessibility regression

For the full mutating sequence, follow the [current browser procedure](../../README.md#q20-journeys) instead of manually preparing records in step 2.

The [browser script](../../frontend/accessibility.mjs) supplements manual testing ([D33](../../README.md#d33), [K9](../../README.md#k9)). Playwright drives focus, touch and viewport changes; axe scans the rendered states. Both are pinned development dependencies, not runtime UI libraries. The script does not submit or decide leave. It uses real sign-in and sign-out, intercepts selected failures and empty reads, and fixes the browser date to 22 December 2026 for deterministic calendar navigation. It does not change the server clock.

1. Use a separate Compose project, a separate environment file with fresh credentials, and a port override replacing the default bindings. Set `FRONTEND_ORIGIN=http://localhost:13191`, `NEXT_PUBLIC_API_BASE_URL=http://localhost:18191` and publish only `127.0.0.1:13191:3000`, `127.0.0.1:18191:8080` and `127.0.0.1:18192:8025`. Rebuild the frontend with that API URL. Do not point the browser at the development project.
2. Prepare Employee 1 with a Pending, an Approved and a Rejected request. The recorded run used 11–13 January 2027 (Rejected, Approved, Pending respectively), with 5–6 January available. The updated range check needs 4–6 January available. To reproduce all four badges and the occupied half, use 7 January AM (Approved), 11 January (Rejected), 12 January (Cancelled) and 13 January (Pending) in 2027. If these fixture dates are past the business date, use an isolated historical snapshot or create equivalent requests on later eligible dates. The assessment allocation window still applies.
3. From `frontend`, after `npm ci`, run `npx playwright install chromium`. Supply the isolated demo password through `UI19_PASSWORD` in the test process and run `node accessibility.mjs`. Optionally set `UI19_CHROMIUM` to the installed full Chromium executable and `UI19_SCREENSHOTS` to a fresh capture directory. Do not overwrite historical evidence. The separate mutation, SQL, Mailpit, contrast and real tab-zoom observations above are not all repeated by this script.

## Final frontend coverage audit

**22 December 2026, Mauritius · [#19](https://github.com/aspyring/leave/issues/19).** The agent checked the accepted colour revision (`741cd99`), corrected [B27](../../README.md#b27) in `6c096a0` and retained the [browser journeys](../../frontend/journeys.mjs) in `6585a26`. **66 Pass, 0 Fail and 4 Not Tested** across the rows below. The tables cover the delivered screens, not all permutations of data, devices or errors. The result is for the stated scenario after retest. “Prior” identifies reused browser observations, not a fresh run. No API or unit test alone earns a browser pass.

**Evidence key.** A = final [accessibility script](../../frontend/accessibility.mjs); J = final [journeys](../../frontend/journeys.mjs); P = additional agent Playwright probes on the same build, with observations recorded in the rows; S = [independent SQL and inbox checks](#audit19-results). “Injected” means the browser intercepted a response or network failure, not that the service itself failed. For the earlier visual samples see [browser evidence](#browser-evidence) and the [colour review](#colour-and-calendar-follow-up).

### Entry, sessions and appearance

Covers [FR-01](../../README.md#fr-01), [NFR-04](../../README.md#nfr-04), [NFR-06](../../README.md#nfr-06), [D61](../../README.md#d61), [K3](../../README.md#k3), [QA10](../../README.md#qa10), [QA34](../../README.md#qa34), [QA44](../../README.md#qa44), [QA46](../../README.md#qa46) and [QA48](../../README.md#qa48).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| Guest and protected routes | Require login before showing private data | The root opened sign-in and both protected routes redirected guests | Chromium navigation | P and prior [routing](Implementation.md#issue-12-frontend-authentication-verification) | Pass |
| Email and password | Explain missing or malformed values and focus the first error | Empty submission focused email. Invalid email and a 1,025-character password showed separate errors | Keyboard and field input | A, P | Pass |
| Show and hide password | Toggle masking without submitting | Space revealed the password. The agent toggled it again before sign-in | Keyboard | A, login | Pass |
| Incorrect credentials | Show a generic error and allow retry | A real wrong password showed the generic error. After an injected 401 the error took focus and retry succeeded | Real and injected login | P, A | Pass |
| Sign in and reload | Show progress, avoid duplicates and open the correct home | Both employees and the manager reached their own home. Held login sent one POST under repeated Enter and reload retained identity | Chromium and prior delayed response | J, A and [authentication](Implementation.md#issue-12-frontend-authentication-verification) | Pass |
| Wrong role route | Do not show the other role's controls | Employee visiting manager returned to employee and vice versa | Direct navigation | P | Pass |
| Session check and Retry | Hide private content until identity is known | Delayed checks showed progress. Failed checks hid the dashboard and Retry restored the focused queue heading | Injected reads | A and prior [authentication](Implementation.md#issue-12-frontend-authentication-verification) | Pass |
| Loss of session | Return to sign-in with an explanation | Clearing cookies then refreshing removed private data. An injected queue 401 focused Sign in | Cookie removal and injected read | P, A | Pass |
| Natural one-hour expiry | Revalidate on the next visible check | No uninterrupted hour elapsed in Chromium. Exact expiry is API evidence only | Not run in browser | [Expiry boundary](Implementation.md#issue-12-frontend-authentication-verification) | Not Tested |
| Second tab replaces employee | Discard the old form and rows even for the same role | After the second tab switched accounts, the resumed first tab showed request 6, not 4 or the open form | Shared cookies and dispatched visibility event | J | Pass |
| Second tab signs out or switches role | Remove the old dashboard after revalidation | The resumed tab showed session loss. The candidate previously saw login after a manager switch | Two tabs | J and [candidate observation](../../README.md#candidate-manual-qa---multi-tab-authentication) | Pass |
| Sign out and retry | Do not promise logout on failure | A 503 focused the warning. Retry returned to sign-in with the theme intact | Injected failure then real logout | A | Pass |
| System appearance | Follow OS changes while System is selected | Light changed to dark and back without reload | Emulated OS changes | A | Pass |
| Explicit Light and Dark | Retain the choice through reload and sign-out | Both selections persisted. No hydration error was reported | Keyboard, reload and logout | A | Pass |
| Focus and status colours | Show visible focus and distinguish outcomes without colour alone | Filter outlines measured 7.57:1 and 9.98:1. Four named badges had distinct fills in each theme | Computed paint and keyboard | A | Pass |
| Responsive screens and dialogs | Keep controls within the viewport | No measured horizontal overflow in 288 samples. Earlier 200% zoom reached Done and Confirm rejection | Viewport checks and prior real zoom | A and [zoom evidence](#results-and-limits) | Pass |
| Other browsers and assistive technology | Check equivalent navigation and announcements | The agent did not test Firefox, Safari, physical touch devices or screen readers | Not run | Chromium and emulated touch only | Not Tested |

### Employee home and request details

Covers [FR-03](../../README.md#fr-03), [FR-06](../../README.md#fr-06), [FR-08](../../README.md#fr-08), [R4](../../README.md#r4), [R7](../../README.md#r7), [R13](../../README.md#r13), [R15](../../README.md#r15), [D62](../../README.md#d62), [K7](../../README.md#k7), [QA15](../../README.md#qa15), [QA19](../../README.md#qa19) and [QA38](../../README.md#qa38).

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
| Decision wins before cancellation | Show the saved decision rather than retrying withdrawal | Earlier manager-first races returned Approved or Rejected, explained the outcome and removed Cancel request | Prior browser race | [Stale actions](Implementation.md#issue-15-cancellation-verification) | Pass |
| Interrupted cancellation | Do not infer success or retry blindly | Aborted write and failed recovery hid actions until Refresh. Earlier lost committed receipt reloaded Cancelled without a success toast | Injected failures | P and prior [recovery](Implementation.md#issue-15-cancellation-verification) | Pass |
| Employee details after decision | Show the saved manager, local time and rejection reason only where relevant | Approval showed manager 3, 05:49 Mauritius and no reason. Both owners read the complete saved rejection text | Fresh reads and SQL | J, P, S | Pass |
| Pending edit | Excluded from delivery | No editor exists under [D63](../../README.md#d63). This does not pass [QA23](../../README.md#qa23) or the editing part of [QA24](../../README.md#qa24) | Not run | [FR-11](../../README.md#fr-11), [R11](../../README.md#r11) | Not Tested |

### New request and calendar

Covers [FR-02](../../README.md#fr-02), [FR-07](../../README.md#fr-07), [FR-09](../../README.md#fr-09), [FR-12](../../README.md#fr-12), [R3](../../README.md#r3), [R5](../../README.md#r5), [R6](../../README.md#r6), [R9](../../README.md#r9), [R10](../../README.md#r10), [R16](../../README.md#r16), [R17](../../README.md#r17), [R20](../../README.md#r20), [K4](../../README.md#k4), [K6](../../README.md#k6), [QA1](../../README.md#qa1), [QA7](../../README.md#qa7), [QA16](../../README.md#qa16)–[QA18](../../README.md#qa18), [QA21](../../README.md#qa21), [QA22](../../README.md#qa22), [QA25](../../README.md#qa25), [QA36](../../README.md#qa36), [QA37](../../README.md#qa37) and [QA40](../../README.md#qa40).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| New request and Submit request | Require type and dates | Blank submission focused type and kept its error through mode change. Annual and Sick both saved | Keyboard and real submissions | A, J | Pass |
| Full day and Half day | Keep compatible single dates without hidden charges | 12 January changed from one day to 0.5 with Morning and back to one. Earlier checks covered clearing incompatible ranges | Radio controls | P and [half days](Extensions.md#half-day-verification) | Pass |
| Month and year selectors, previous and next | Navigate only within the supported window | Reverse Tab reached both arrows and both selectors. Years were 2026 and 2027 with outer arrows disabled at the bounds | Keyboard and disabled states | J, P | Pass |
| Date grid and dismissal | Allow exploration without closing on selection | Arrows, PageDown, click and tap kept the grid open. Tab beyond Done reached Refresh availability | Keyboard, mouse and touch | A | Pass |
| Use this day and Done | Complete one day explicitly then close | Tab reached Clear dates then Use this day. Enter twice completed one day and dismissed the picker | Keyboard | J, P | Pass |
| Clear dates and Escape | Clear the value explicitly and preserve selection on dismissal | Clear returned Choose dates. Escape after browsing retained the two-day estimate and returned focus to the trigger | Keyboard | A, J | Pass |
| Range order | Never send reversed bounds | Choosing 29 then 24 December displayed 24–29 December | Keyboard | P | Pass |
| Past date and midnight | Block yesterday using Mauritius time | 21 December was disabled. A valid 22 December became past when the mounted form resumed at 20:00 UTC in a Los Angeles browser | Browser clock and visibility event | J | Pass |
| Cross-year range | Reject before sending | 31 December to 4 January showed same-year guidance. Submit focused dates and sent no POST | Browser request counter | J, P | Pass |
| Zero working days | Reject holiday-only and weekend-only periods | Christmas alone and 26–27 December showed no working days. Christmas and Saturday were disabled in half-day mode | Date grid and feedback | J | Pass |
| Inclusive working days | Exclude weekends and holidays once | 24–28 December previewed two. Friday to Monday previously saved two across both roles | Browser preview and prior submission | P and [working days](Implementation.md#issue-18-working-day-consistency) | Pass |
| Provisional holiday | Identify and exclude the provisional date | March showed provisional Eid-Ul-Fitr. 9–11 March previewed two days. Earlier 10–15 March saved two | Dropdown and prior submission | J and [holiday range](Extensions.md#half-day-verification) | Pass |
| Holiday read failure and both Retry holidays buttons | Do not invent an estimate. Restore the correct year | Form retry retained focus on dates. Calendar retry restored New Year. Earlier failed reads hid estimates and still allowed server validation | Injected reads | A, J and [holiday recovery](Extensions.md#half-day-verification) | Pass |
| Booking failure and Refresh availability | Distinguish unknown from free | Failed bookings showed unavailable. Refresh removed the warning and reloaded the snapshot | Injected read | J | Pass |
| Selected range and unavailable colours | Keep endpoints, interior and disabled dates legible | Hovered end measured 9.93:1 light and 13.34:1 dark. Interior measured 7.07:1 and 6.71:1. Disabled dates measured 5.41:1 and 5.84:1 | Resolved colours and mouse hover | A | Pass |
| Full-day submission | Reserve the displayed charge and return to the saved year | Three January full days saved as Pending at one day each. Annual dropped from 21.5 to 18.5 | Browser POST and list | J, S | Pass |
| Half-day period | Require an explicit AM or PM choice | Missing choice showed Select a period. Morning previewed and saved 0.5 | Submit and radio controls | J | Pass |
| Complementary halves | Permit opposite periods across types, not the same half twice | On 8 January Annual AM disabled Morning. Sick PM saved another 0.5. Both together disabled the date | Browser and SQL | J, S | Pass |
| Active overlap and released dates | Check the entire inclusive range and free terminal dates | 6–8 January conflicted with the seventh. Approved and Pending blocked full days. Rejected and Cancelled dates were selectable | Grid and preview | J, P | Pass |
| Stale booking | Recheck on the server | Earlier stale submission produced 409. Refresh after release enabled selection | Prior browser race | [Availability](Extensions.md#half-day-verification) | Pass |
| Insufficient balance | Warn and honour the API refusal | 4–29 January exceeded Sick allowance. The server error appeared and history stayed empty. Earlier half-day checks used the last 0.5 and refused another | Real browser submission | J and [half days](Extensions.md#half-day-verification) | Pass |
| Late read | Ignore superseded results | A held list returned 401 after navigation without replacing the form. An earlier late holiday response left the selected year intact | Injected timing | J and [calendar evidence](Extensions.md#half-day-verification) | Pass |
| Unconfirmed submission | Prevent repeated writes and allow reconciliation | Aborting the POST left Submit disabled after repeated Enter, with one attempt. A previously dropped 201 was found in My requests | Injected interruption | J and [earlier submission](Implementation.md#issue-13-employee-frontend-verification) | Pass |

### Manager review, history and notifications

Covers [FR-04](../../README.md#fr-04), [FR-05](../../README.md#fr-05), [FR-10](../../README.md#fr-10), [FR-13](../../README.md#fr-13), [R1](../../README.md#r1), [R2](../../README.md#r2), [R8](../../README.md#r8), [R12](../../README.md#r12), [R14](../../README.md#r14), [R19](../../README.md#r19), [R21](../../README.md#r21), [R22](../../README.md#r22), [K5](../../README.md#k5), [K12](../../README.md#k12), [QA2](../../README.md#qa2), [QA3](../../README.md#qa3), [QA8](../../README.md#qa8), [QA12](../../README.md#qa12)–[QA14](../../README.md#qa14), [QA47](../../README.md#qa47) and [QA50](../../README.md#qa50)–[QA55](../../README.md#qa55).

| Scenario | Expected behaviour | Actual observation | Verification method | Evidence | Result |
|---|---|---|---|---|---|
| Pending requests and Refresh | Show shared work oldest first and distinguish loading, empty and failure | The queue showed 4 then 5 from different employees. Held and empty reads gave separate messages. Failed reads recovered on Refresh | Real and injected reads | A, J, P | Pass |
| Review and return | Require a current Pending snapshot | A 404 hid decisions. Refresh restored review and Pending requests returned to the queue | Injected detail and keyboard | P | Pass |
| Approve, Reject, Cancel and Escape | Contain focus and permit a safe exit | Approval started on Cancel, rejection on the reason. Reverse Tab wrapped to confirmation. Escape restored each trigger and Cancel dismissed approval | Keyboard | A, J | Pass |
| Confirm approval | Record the decision without charging twice | Request 1 showed approval feedback and a saved Morning charge of 0.5. The final balance matched one charge | Real decision and SQL | J, P, S | Pass |
| Stale approval | Refuse a cancelled revision | Confirmation after cancellation warned that the item had changed. Request 3 stayed Cancelled with no email | Two contexts and SQL | J, S | Pass |
| Rejection reason | Require substantive text and retain focus on errors | Blank and whitespace failed. Blank returned focus to the field. Earlier server validation also returned focus | Keyboard and prior injected error | A, P and [feedback](#results-and-limits) | Pass |
| Long name and reason | Keep text and actions inside the dialog and details | After [B27](../../README.md#b27), a 120-character name and 1,215-character reason fitted sampled queue, dialog, history and owner views | Browser width assertions | J, 320/768/1,280 pixels | Pass |
| Confirm rejection | Trim the reason and release the reservation | Request 2 showed rejection feedback. Annual rose from 19.5 to 20.5. The complete trimmed reason reached the owner | Real decision and SQL | J, S | Pass |
| Unconfirmed decision and failed refresh | Do not replay or silently discard a same-version draft | Aborted rejection and queue 503 showed separate errors. Refresh and reopening 4 restored the draft | Injected write and read failures | P | Pass |
| Lost committed receipt | Warn even if the write actually succeeded | After the real 200 for request 6 was dropped, history and employee detail showed Rejected. Sick returned to 15 | Intercepted response after commit | J, S | Pass |
| Confirmed decision then failed read | Keep success distinct from a refresh error | An earlier confirmed approval remained distinguishable from a failed queue read | Prior browser injection | [Feedback](#results-and-limits) | Pass |
| Decision history and Outcome | Show decisions newest first and filter locally | All showed 6, 2, 1. Approved showed one and Rejected two. Pending and Cancelled were absent | Real list and keyboard | A, P | Pass |
| History loading, empty, error and Refresh | Distinguish empty history from no matches or a failed read | Held and empty responses showed separate states. A 503 recovered with Rejected retained. Earlier checks distinguished an empty filter | Injected reads and prior browser | A and [history](Extensions.md#manager-history-verification) | Pass |
| Open decision and Back to history | Show read-only details and restore the filter | No Approve or Reject appeared. The saved manager, time and period were visible. Back retained Rejected and Refresh returned to the list | Keyboard and article inspection | A, J, P | Pass |
| Mailpit recipients and content | Notify only the owner on decisions | Three decisions yielded three single-recipient messages. Rejections preserved the long plain text and encoded HTML. Cancellation and stale approval added none | Real UI writes and Mailpit API | J, S | Pass |
| Email links | Require sign-in and show the saved outcome | Both links opened a protected route in fresh contexts. After sign-in each owner saw the correct decision | Prior browser navigation | [Email checks](Extensions.md#decision-email-verification) | Pass |
| Decision screen during delivery failure | Do not reverse a committed outcome | Prior offline browser fetches completed and four decisions were not replayed. Those timings do not establish what the manager saw on screen | No confirmed UI observation during outage | [Service evidence](Extensions.md#decision-email-verification) | Not Tested |

<a name="audit19-results"></a>
### Final regression evidence

- **Environment.** The agent used the production builds in Compose project `audit19`, the [isolated ports](#running-the-accessibility-regression), fresh credentials and separate database and Mailpit volumes. After the targeted retest the agent started the final run with empty volumes. After recording results and checking project labels, the agent removed only the audit containers, network, volumes and project images. The normal stack remained running.
- **Repeatability.** For this dated fixture use 22 December 2026 in Mauritius, an empty isolated stack with fresh request sequences and the [browser setup](#running-the-accessibility-regression). Before the first sign-in, set the synthetic second employee's display name to 120 consecutive capital Z characters in the isolated database. From the frontend directory run `node journeys.mjs` **instead of** manually preparing requests, then `node accessibility.mjs`. The first script changes data and depends on these dates, IDs and allocations. Do not run it against existing records. The rollover probe advances only the mounted browser form. Other dates require an equivalent isolated clock or revised fixtures, not a change to production rules.
- **Execution.** The final journey run stopped at an ambiguous selector because the form and calendar both offered Retry holidays. The agent scoped the selector to the dialog and reran the affected final section successfully against the same fixtures, without replaying writes. The corrected script was therefore verified in sections, not in a second uninterrupted run. The accessibility run completed with **48 scans, zero findings and 288 width checks** across six widths in both themes. Keyboard traversal and direct control activation are distinct: pressing Enter on a targeted locator does not by itself prove Tab order.
- **SQL.** Independent reads of `leave_requests` showed Approved (#1), Rejected (#2 and #6), Cancelled (#3) and Pending (#4 and #5). Only the three decisions had manager 3 and a decision timestamp. Both rejection reasons were 1,215 characters. Pending versions were 1 and all terminal versions were 2. All eight `leave_balances` rows matched: 2026 remained 22/15 for each employee. In 2027 Employee 1 had 20.5 Annual (22 − 0.5 − 1), Employee 2 had 21.5 (22 − 0.5) and both had 15 Sick.
- **Inbox.** Mailpit's message list and individual message endpoints showed 1 and 2 for Employee 1 and 6 for Employee 2, one recipient each. Both rejected messages contained the unbroken 1,200-character segment in plain text and encoded the angle brackets and ampersand in HTML. This is local capture, not proof of external delivery.
- **Other layers.** `node --test *.test.mjs` passed 43 tests with no failures or skips (balances, calendar keys, working days, availability and saved response validation). `npm run lint -- --max-warnings 0`, `npm run typecheck`, `npm run build` and the Compose builds passed. No backend code changed. The [previous 248 backend passes](#results-and-limits) were reused, not rerun or counted as UI tests. Direct access denials, forged payloads, exact token expiry, [R18](../../README.md#r18) locking, rollback and delivery fault injection remain separate service evidence, including [QA4](../../README.md#qa4), [QA5](../../README.md#qa5), [QA11](../../README.md#qa11), [QA20](../../README.md#qa20), [QA29](../../README.md#qa29), [QA35](../../README.md#qa35) and [QA39](../../README.md#qa39). [QA43](../../README.md#qa43) load testing and candidate sign-off remain outstanding.
