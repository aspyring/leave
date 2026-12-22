# Mauritius holiday calendar and sources

[Assessment report](../README.md) · Run commands from the repository root unless stated otherwise.

## Mauritius public holidays

**Calendar checked on 21 December 2026.** The [reviewed seed](../backend/Data/PublicHolidaySeed.cs) covers 15 distinct dates in 2026 and 16 in 2027, including weekends. Each year has ten weekday exclusions on the published dates. The candidate independently checked the amended 2026 list, the 2027 list and the additional-day communiqué. The agent rechecked the [Prime Minister’s Office publications](https://pmo.govmu.org/SitePages/ViewCommunique.aspx) against the database before handover.

- [General Notice 611 of 2026](https://pmo.govmu.org/Communique/GN_No._611-Amendment_to_Public_Holidays_2026.pdf), dated 25 May and posted on 3 June 2026, supersedes the original date for Ganesh Chaturthi. Use Tuesday 15 September, **not** 16 September.
- [Government Gazette 59, 13 August 2026, Act 13, section 46 and Eighth Schedule](https://mauritiusassembly.govmu.org/mauritiusassembly/wp-content/uploads/2026/08/Act1326.pdf) amended the Sunday rule. The [2 October 2026 communiqué](https://pmo.govmu.org/Communique/Communiqu%C3%A9_PMO_Public%20Holiday.pdf) adds Monday 9 November following Divali. Do not apply this retrospectively to February or generate substitutes for Saturdays.
- [General Notice 1088 of 2026](https://pmo.govmu.org/Communique/Public_Holidays_2027.pdf), dated 31 August and posted on 2 October 2026, includes Monday 6 September 2027 following Ganesh Chaturthi. The two Monday descriptions below are explanatory labels, not additional festival names. The notices use different spellings for Ugaadi and Ougadi.
- Both notices qualify Eid-Ul-Fitr by moon visibility. [Local reporting on 19 March 2026](https://defimedia.info/eid-ul-fitr-celebree-ce-samedi-21-mars-maurice) corroborates 21 March 2026. No separate final government sighting notice was located. **10 March 2027 remains provisional** ([D53](../README.md#d53)); the API sends the qualifier separately. The older 2026 portal link returned 404. The amended notice was available. The posted dates above are PMO publication records, not inferred Gazette issue dates. No further applicable change was found in the sources checked; this does not rule out later announcements.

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

**How a deduction works.** Under the employee lock, the [request service](../backend/Leave/LeaveRequestService.cs) reads all 31 rows once, checks the count and every date/name pair against the reviewed seed, then supplies the selected year to the [pure calculator](../backend/Leave/LeaveCalculator.cs). The date key prevents duplicates. This small, fixed read detects missing dates even outside the requested range. A mismatch anywhere blocks both calendar reads and new submissions with a safe 500 rather than a false estimate or reservation. It does not prevent a refund based on saved data. The API never uses the seed as a fallback for a failed query.

The calculator counts inclusive weekdays and subtracts only distinct weekday holidays within the range. A Sunday holiday is already excluded; a separately published Monday is excluded in its own right. Calendar overlap still includes both dates ([D41](../README.md#d41)). For example, 11–12 and 12–15 March 2027 each cost one working day but cannot both be active for one employee. The [form](../frontend/src/components/leave-form.tsx) uses the same database calendar and compares ISO dates without converting them to the device’s local time.
