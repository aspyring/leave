-- Run with psql -v ON_ERROR_STOP=1 inside the empty, disposable performance database only.
BEGIN;
DO $$
BEGIN
  IF current_database() <> 'perf' OR current_user <> 'qa20'
     OR EXISTS (SELECT FROM leave_requests) OR (SELECT count(*) FROM users) <> 3
     OR (SELECT count(*) FROM leave_balances WHERE allocated_days = remaining_days) <> 8 THEN
    RAISE EXCEPTION 'Expected a fresh performance stack';
  END IF;
END $$;

-- Reuse the isolated demo password verifier, not plaintext. All ten principals have distinct IDs.
INSERT INTO users(email, display_name, role, password_hash)
SELECT 'employee' || n || '@example.test', 'Test employee ' || n, role, password_hash
FROM users CROSS JOIN generate_series(3,8) n WHERE email='employee1@example.test';
INSERT INTO users(email, display_name, role, password_hash)
SELECT 'manager2@example.test','Second manager',role,password_hash FROM users WHERE email='manager@example.test';

-- Each employee has eight Pending and eight Approved halves on different working dates.
-- Inactive rows provide realistic list sizes without consuming any entitlement.
WITH dates AS (
  SELECT d, row_number() OVER (ORDER BY d) AS n
  FROM (SELECT date '2027-01-01' + i AS d FROM generate_series(0,240) i) days
  WHERE extract(isodow FROM d) < 6 AND NOT EXISTS (SELECT FROM public_holidays WHERE holiday_date=d)
), fixture AS (
  SELECT u.id, d, n, CASE WHEN n<=8 THEN 'Pending' WHEN n<=16 THEN 'Approved'
    WHEN n<=71 THEN 'Rejected' ELSE 'Cancelled' END AS outcome,
    timestamptz '2026-12-01 00:00:00+00' + n * interval '1 hour' AS created
  FROM dates CROSS JOIN users u WHERE u.role='Employee' AND n<=125
)
INSERT INTO leave_requests(employee_id,leave_type_code,start_date,end_date,day_part,days_taken,
  status,created_at,updated_at,version,decided_by_id,decided_at,rejection_reason)
SELECT id, CASE WHEN n%2=0 THEN 'Annual' ELSE 'Sick' END, d,d,
  CASE WHEN n>16 THEN 'FullDay' WHEN n%2=0 THEN 'Morning' ELSE 'Afternoon' END,
  CASE WHEN n>16 THEN 1 ELSE 0.5 END, outcome,created,
  CASE WHEN outcome='Pending' THEN created ELSE created+interval '1 minute' END,
  CASE WHEN outcome='Pending' THEN 1 ELSE 2 END,
  CASE WHEN outcome IN ('Approved','Rejected') THEN (SELECT id FROM users WHERE email='manager@example.test') END,
  CASE WHEN outcome IN ('Approved','Rejected') THEN created+interval '1 minute' END,
  CASE WHEN outcome='Rejected' THEN 'Synthetic cover requirement' END
FROM fixture ORDER BY n,id;

-- Both categories consume eight halves in 2027. Do not repair or reset pre-existing history.
INSERT INTO leave_balances(employee_id,leave_type_code,calendar_year,allocated_days,remaining_days)
SELECT id, code, y, allowance, allowance FROM users
CROSS JOIN (VALUES ('Annual',22), ('Sick',15)) t(code,allowance)
CROSS JOIN (VALUES (2026),(2027)) years(y)
WHERE role='Employee' AND NOT EXISTS (SELECT FROM leave_balances WHERE employee_id=users.id);
UPDATE leave_balances SET remaining_days=allocated_days-4 WHERE calendar_year=2027;
DO $$
BEGIN
  IF (SELECT count(*) FROM leave_requests) <> 1000 OR (SELECT count(*) FROM leave_balances) <> 32 THEN
    RAISE EXCEPTION 'Unexpected seed counts';
  END IF;
END $$;
COMMIT;
