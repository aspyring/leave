-- Run with psql -X -v ON_ERROR_STOP=1. This report never writes or repairs data.
-- Use one snapshot so the history and entitlement reports describe the same committed state.
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
SELECT current_database(), current_user, to_regclass('public.leave_balances') IS NOT NULL AS has_balances;
SELECT to_regclass('public.leave_balances') IS NOT NULL AS has_balances \gset

-- Include terminal history: unsupported records require review even if they consume no days.
SELECT r.employee_id, r.leave_type_code, extract(year FROM r.start_date) AS requested_year,
       r.status, count(*) AS conflicting_requests
FROM leave_requests r JOIN users u ON u.id = r.employee_id
WHERE u.role <> 'Employee' OR r.leave_type_code NOT IN ('Annual', 'Sick')
   OR extract(year FROM r.start_date) NOT IN (2026, 2027)
GROUP BY 1, 2, 3, 4 ORDER BY 1, 2, 3, 4;

-- Build every expected key, even for employees without requests. The full join also exposes stored keys
-- outside policy. Only active requests contribute their original saved durations.
WITH policy AS (
    SELECT u.id AS employee_id, t.leave_type_code, y.calendar_year, t.days
    FROM users u CROSS JOIN (VALUES ('Annual', 22), ('Sick', 15)) t(leave_type_code, days)
    CROSS JOIN (VALUES (2026), (2027)) y(calendar_year)
    WHERE u.role = 'Employee'
), usage AS (
    SELECT employee_id, leave_type_code, extract(year FROM start_date)::int AS calendar_year,
           sum(days_taken) AS consumed
    FROM leave_requests WHERE status IN ('Pending', 'Approved')
    GROUP BY 1, 2, 3
), stored AS (
-- Before migration the table need not exist. Substitute an empty relation with matching column types
-- rather than querying a missing table.
\if :has_balances
    SELECT employee_id, leave_type_code, calendar_year, allocated_days, remaining_days FROM leave_balances
\else
    SELECT NULL::bigint AS employee_id, NULL::text AS leave_type_code, NULL::int AS calendar_year,
           NULL::numeric AS allocated_days, NULL::numeric AS remaining_days WHERE false
\endif
)
SELECT employee_id, leave_type_code, calendar_year, days AS policy_days,
       coalesce(consumed, 0) AS active_days, days - coalesce(consumed, 0) AS expected_remaining,
       allocated_days, remaining_days,
       CASE WHEN days IS NULL THEN 'STOP: unsupported balance'
            WHEN consumed > days THEN 'STOP: excess usage'
            WHEN allocated_days IS NULL THEN 'missing: initialise'
            WHEN allocated_days <> days OR remaining_days <> days - coalesce(consumed, 0)
                THEN 'STOP: inconsistent balance'
            ELSE 'consistent' END AS result
FROM policy FULL JOIN stored USING (employee_id, leave_type_code, calendar_year)
LEFT JOIN usage USING (employee_id, leave_type_code, calendar_year)
ORDER BY 1, 2, 3;
COMMIT;
