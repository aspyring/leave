# Database upgrade and reconciliation

[Assessment report](../README.md) · Run commands from the repository root unless stated otherwise.

## Upgrading an existing database

Startup applies migrations automatically. The following procedure is for that later, approved upgrade, not a prerequisite for a fresh installation. Keep the existing project name, configuration and volume.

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
4. Run this [read-only reconciliation report](balance-preflight.sql) against the intended database. It works before and after the balance table exists. Save the output privately, along with counts and an ordered comparison of the historical requests, including durations, timestamps, versions and decisions. Capture existing balance rows as well.

```powershell
Get-Content -Raw ./docs/balance-preflight.sql | docker compose exec -T db psql -X -v ON_ERROR_STOP=1 -U leave -d leave
```

5. Check the database name and role. **Stop** if the first report lists any conflicting requests, the second reports `STOP`, or any query fails. Investigate before asking for an explicit resolution under [D50](../README.md#d50), [D51](../README.md#d51) and [D52](../README.md#d52). Missing rows are expected on the first upgrade. The report calculates what should be available; it never changes data.
6. With approval and a clean preflight, run `docker compose up -d --build --wait` using the same volume. Check the [health endpoints](../README.md#build-and-start) and backend logs. If needed, the earlier balance migration runs first. The [holiday migration](../backend/Data/Migrations/20261220231420_AddPublicHolidays.cs) adds only the calendar table and its constraints. The repeatable seed adds missing dates, but a different name or unexpected date stops startup for review. The initialiser checks each employee in a separate transaction before this instance serves requests. A later failure can leave the migration and earlier employees' valid rows committed. Resolve the conflict rather than dropping the table or restarting an old writer. A subsequent startup rechecks those rows without deducting again.
7. Repeat the report. Expect no conflicting requests and only `consistent` allocations. Confirm that the original users, requests and existing balances are unchanged. Compare the ordered dates and names with the [reviewed calendar](Public-holidays.md#mauritius-public-holidays) using `SELECT holiday_date, name FROM public_holidays ORDER BY holiday_date;`. Verify both years as each employee and repeat after a restart. If verification fails, stop writers and retain the source volume and backup. Investigate on a separate restored copy before authorising any repair or recovery. Do not overwrite the original database as a shortcut.
