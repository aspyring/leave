# Risk reviews by implementation stage

[Assessment report](../../README.md) · Run commands from the repository root unless stated otherwise.

These findings describe the revision under review. See the [risk register](../../README.md#9-risk-register) for the original ratings and remaining exposure.

## Authentication and browser workflows

Related delivery controls: [K1](../../README.md#k1) limits [#8](https://github.com/aspyring/leave/issues/8) to backend authentication; [K2](../../README.md#k2) covers reviewer key setup and Compose startup; [K8](../../README.md#k8) favours framework primitives; [K9](../../README.md#k9) pairs changes with incremental tests; [K10](../../README.md#k10) reconciles contracts and evidence here; [K11](../../README.md#k11) records AI contributions and interview rationale.

**[#12](https://github.com/aspyring/leave/issues/12) risk review:** [K3](../../README.md#k3) was mitigated for the tested sign-in interface but remains open. See [#12 evidence](Implementation.md#issue-12-frontend-authentication-verification) for cookie lifecycle ([K3.2](../../README.md#k3-2), [K3.3](../../README.md#k3-3), [K3.4](../../README.md#k3-4), [K3.6](../../README.md#k3-6), [K3.7](../../README.md#k3-7), [K3.8](../../README.md#k3-8)), exact-origin CORS/CSRF ([K3.5](../../README.md#k3-5), [K3.8](../../README.md#k3-8)) and generic failures ([K3.9](../../README.md#k3-9)). Browser role checks support [R1](../../README.md#r1) and [R8](../../README.md#r8); API policies and [R15](../../README.md#r15) ownership remain authoritative. The checks did not change the risks from token reuse, a shared host, cross-site scripting (XSS) or outdated role claims.

[K10](../../README.md#k10) was mitigated for this increment by reconciling setup, [F1](../../README.md#f1), [F7](../../README.md#f7) and evidence; final documentation and full workflow QA remain open.

**[#13](https://github.com/aspyring/leave/issues/13) risk review** ([#13 evidence](Implementation.md#issue-13-employee-frontend-verification)): [K3](../../README.md#k3) ([K3.4](../../README.md#k3-4), [K3.5](../../README.md#k3-5), [K3.8](../../README.md#k3-8), [K3.10](../../README.md#k3-10), [K3.11](../../README.md#k3-11)) - role guard, identity-keyed views, aborted stale reads, immediate reauthentication on 401 and a three-field POST support server authorisation. Cookies remain shared across ports; use separate profiles. Already rendered data can lag another tab’s session change until revalidation.

[K4.1](../../README.md#k4-1) - disable duplicate submits and never replay an ambiguous write automatically. A refresh can race a still-running transaction; a repeated submission is not guaranteed to have the same effect as one submission.

[K6.1](../../README.md#k6-1) - compare calendar dates with today in Mauritius and display saved days, not an estimate; device-clock drift remains possible.

[K9](../../README.md#k9) - sampled keyboard and width checks are not a full accessibility audit.

[K1](../../README.md#k1), [K10](../../README.md#k10), [K11](../../README.md#k11) - keep adjacent work separate, record actual browser coverage and retain candidate review.

**[#14](https://github.com/aspyring/leave/issues/14) risk review** ([#14 evidence](Implementation.md#issue-14-manager-frontend-verification)): [K3](../../README.md#k3) ([K3.4](../../README.md#k3-4), [K3.5](../../README.md#k3-5), [K3.7](../../README.md#k3-7), [K3.8](../../README.md#k3-8), [K3.10](../../README.md#k3-10), [K3.11](../../README.md#k3-11)) - the existing role guard and identity-keyed layout isolate the queue. Reads are cancelled on view changes; POSTs carry the reviewed version and only a rejection adds a reason. The API still enforces access. Shared-host cookies, cross-tab revalidation delay and the [accepted replay window](../../README.md#k3-6) remain.

[K5](../../README.md#k5) and [K4.1](../../README.md#k4-1) - a confirmed decision uses the opened detail, not the list or a later refetch. The dialog blocks repeat actions during the write. A conflict or uncertain outcome discards confirmation and reloads the queue; another POST requires fresh detail and explicit confirmation. A read may race a late commit; the server lock and version check, not the disabled button, prevent two decisions.

[K6.1](../../README.md#k6-1) - render persisted days and ISO dates, with Mauritius timestamps.

[K9](../../README.md#k9) - the keyboard and contrast samples do not constitute an accessibility audit.

[K1](../../README.md#k1), [K10](../../README.md#k10), [K11](../../README.md#k11) - keep history and balance work separate, retain evidence and require candidate review.

**[#15](https://github.com/aspyring/leave/issues/15) risk review** ([evidence](Implementation.md#issue-15-cancellation-verification)).

[K3](../../README.md#k3), [K3.10](../../README.md#k3-10), [K3.11](../../README.md#k3-11): policy, CSRF, owner predicate and strict DTO prevent cross-employee writes and client-selected business fields. Existing cookie and role-drift limitations remain.

[K4](../../README.md#k4), [K4.1](../../README.md#k4-1): all writers lock the same employee first; a waiting submission sees a committed cancellation, but a submission checked first still conflicts. The three-second command timeout remains; direct SQL can bypass this protocol.

[K5](../../README.md#k5): stale managers cannot overwrite cancellation, or vice versa. An uncertain POST may commit after a recovery read, so even a freshly displayed Pending action still requires confirmation and a server-side version check.

## Employee and manager APIs

For [#9](https://github.com/aspyring/leave/issues/9), [K1](../../README.md#k1) tracks scope pressure from neighbouring issues (see the [#18](https://github.com/aspyring/leave/issues/18) clarification below). [K10](../../README.md#k10) covers drift between the tracker, this README and local guidance: the repository-level instruction/context files were absent, so the available global instructions, historical context and approved design informed delivery. No historically removed files were restored. The parent risks and ratings did not change during that work; [K5](../../README.md#k5) was unverified at the end of [#9](https://github.com/aspyring/leave/issues/9).

**[#10](https://github.com/aspyring/leave/issues/10) risk review** ([evidence](Implementation.md#issue-10-manager-endpoint-verification)): [K3.3](../../README.md#k3-3)–[K3.5](../../README.md#k3-5), [K3.7](../../README.md#k3-7) and [K3.10](../../README.md#k3-10)–[K3.11](../../README.md#k3-11) were checked on manager routes ([FR-01](../../README.md#fr-01), [FR-03](../../README.md#fr-03), [FR-04](../../README.md#fr-04), [NFR-04](../../README.md#nfr-04), [D42](../../README.md#d42), [D46](../../README.md#d46)–[D49](../../README.md#d49), [R1](../../README.md#r1), [R15](../../README.md#r15), [QA4](../../README.md#qa4), [QA5](../../README.md#qa5), [QA34](../../README.md#qa34), [QA35](../../README.md#qa35)).

[K4](../../README.md#k4) and [K4.1](../../README.md#k4-1): decisions and submissions queued on the same employee; timeout and injected failure left the original row intact ([R5](../../README.md#r5), [R18](../../README.md#r18), [D21](../../README.md#d21), [QA17](../../README.md#qa17), [QA39](../../README.md#qa39), [QA45](../../README.md#qa45)).

[K5](../../README.md#k5): a stale Pending version and competing decisions returned 409 without overwriting the winner ([FR-04](../../README.md#fr-04), [FR-05](../../README.md#fr-05), [NFR-05](../../README.md#nfr-05), [D22](../../README.md#d22), [R19](../../README.md#r19), [QA8](../../README.md#qa8), [QA24](../../README.md#qa24), [QA29](../../README.md#qa29)). UI recovery and balance checks are not verified.

[K1](../../README.md#k1), [K9](../../README.md#k9), [K10](../../README.md#k10), [K11](../../README.md#k11): keep history and balances out of [#10](https://github.com/aspyring/leave/issues/10), separate direct API evidence from browser QA, document the [#16](https://github.com/aspyring/leave/issues/16) boundary and review the [decision service](../../backend/Leave/LeaveRequestService.cs) against [F3](../../README.md#f3). Candidate review and final handover remain open ([QA31](../../README.md#qa31), [QA32](../../README.md#qa32), [QA42](../../README.md#qa42)).
