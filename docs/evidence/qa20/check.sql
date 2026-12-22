-- Read-only checks. The expected grid detects missing entitlements even when consumption is zero.
WITH expected AS (
  SELECT u.id AS employee_id, t.code AS leave_type_code, y AS calendar_year,
         CASE t.code WHEN 'Annual' THEN 22 WHEN 'Sick' THEN 15 END AS allowance
  FROM users u CROSS JOIN leave_types t CROSS JOIN (VALUES(2026),(2027)) years(y)
  WHERE u.role='Employee'
), usage AS (
  SELECT employee_id,leave_type_code,extract(year FROM start_date)::int AS calendar_year,
         sum(days_taken) AS reserved
  FROM leave_requests WHERE status IN ('Approved','Pending') GROUP BY 1,2,3
)
SELECT 'balances',count(*),sum(allocated_days),sum(coalesce(reserved,0)),sum(remaining_days),
  count(*) FILTER (WHERE allowance IS NULL OR allocated_days IS DISTINCT FROM allowance
    OR remaining_days IS DISTINCT FROM allowance-coalesce(reserved,0)) AS discrepancies
FROM expected FULL JOIN leave_balances USING(employee_id,leave_type_code,calendar_year)
FULL JOIN usage USING(employee_id,leave_type_code,calendar_year);

SELECT status,count(*),sum(days_taken) FROM leave_requests GROUP BY status ORDER BY status;
SELECT 'invalid requests',count(*) FROM leave_requests r
LEFT JOIN users e ON r.employee_id=e.id LEFT JOIN users m ON r.decided_by_id=m.id
LEFT JOIN leave_types t ON t.code=r.leave_type_code
WHERE e.role IS DISTINCT FROM 'Employee' OR t.code IS NULL
 OR (status IN ('Approved','Rejected')) IS DISTINCT FROM (m.role IS NOT DISTINCT FROM 'Manager' AND decided_at IS NOT NULL)
 OR (status='Rejected') IS DISTINCT FROM (nullif(trim(rejection_reason),'') IS NOT NULL)
 OR version <> CASE WHEN status='Pending' THEN 1 ELSE 2 END
 OR (day_part <> 'FullDay' AND (start_date<>end_date OR days_taken<>0.5))
 OR updated_at<created_at OR decided_at<created_at;

-- Inclusive boundaries also conflict on a shared weekend. Opposite halves are the sole exception.
SELECT 'active overlaps',count(*) FROM leave_requests a JOIN leave_requests b
 ON a.employee_id=b.employee_id AND a.id<b.id AND a.start_date<=b.end_date AND b.start_date<=a.end_date
WHERE a.status IN ('Pending','Approved') AND b.status IN ('Pending','Approved')
 AND (a.day_part='FullDay' OR b.day_part='FullDay' OR a.day_part=b.day_part);
