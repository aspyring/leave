# Setup and persistence checks

[Assessment report](../../README.md) · Run commands from the repository root unless stated otherwise.

**Reading the earlier evidence.** The following sections describe individual implementation stages. Their exclusions and outstanding actions refer to the revision tested. They are not additional candidate sign-offs, and their test counts are not cumulative.

## Infrastructure verification

Initial infrastructure verification was performed on 2026-12-18 from the working tree on `main` (base [`eae992e`](https://github.com/aspyring/leave/commit/eae992e)). See the separate clean-checkout results below for the later persistence implementation.

| Check | Observed result |
|---|---|
| Build and versions ([QA41](../../README.md#qa41)) | Local backend build, frontend lint, production build and strict type check passed. Both container builds passed with lockfiles. .NET SDK 10.0.404 (C# 14 default), ASP.NET Core 10.0.15, Npgsql 10.0.4, Node.js 24.13.0, Next.js 16.5.3, React 19.3.1, TypeScript 5.9.3, Tailwind CSS 4.3.5 and PostgreSQL 18.7. shadcn/ui was initialised with CLI 4.24.1. |
| Startup and exposure ([QA26](../../README.md#qa26), infrastructure subset) | All services started. Frontend and API published only on `127.0.0.1`; PostgreSQL was healthy and had no published port. |
| Connectivity ([QA42](../../README.md#qa42), infrastructure subset) | Browser health check reached the API directly. A request with the configured origin received credentialed CORS headers; a different localhost port did not. With PostgreSQL stopped, API liveness stayed at HTTP 200 and the database probe returned HTTP 503. After restart the probe returned HTTP 200. |
| Persistence ([QA9](../../README.md#qa9), infrastructure subset) | Wrote a disposable PostgreSQL marker row, ran `docker compose down` and `docker compose up -d --wait --wait-timeout 120`, read the same marker, then removed the probe table. No leave data was tested. |

## Clean-checkout verification

**Mandatory regression, 2026-12-18:** The agent used a separate clean local clone at the then-verified upstream revision [`74b97ea`](https://github.com/aspyring/leave/commit/74b97ea), with Compose project `mvp7418`, a fresh volume and the default ports. The example alone failed configuration as expected (empty signing key). After the agent set a disposable PostgreSQL password and generated 32 random bytes as above, configuration, both image builds and the documented startup succeeded.

Only ports 3000 and 8080 on 127.0.0.1 were published. Both health checks returned `ok`. All three demo accounts could sign in, and the browser, direct API and database checks succeeded. No extra setup was necessary, but the API needed time to initialise. This checks the tracked files, not a fresh remote download or cold image cache.

After `docker compose down` and `docker compose up -d --wait --wait-timeout 120`, one InitialLeaveSchema migration remained; ordered full-row checksums matched for 3 users, 2 types and 7 requests including decisions. [Owner after restart](mvp-restart.png). Later checks added two requests. The final `down` retained the isolated volume. The development database was not reset.

**Historical setup check:**

| Item | Result |
|---|---|
| Date and revision | 2026-12-18, local clone of [`f2441cb`](https://github.com/aspyring/leave/commit/f2441cb) |
| Commands run | Copied the example environment, set a disposable database password, ran `docker compose config --quiet` and `docker compose up -d --build --wait --wait-timeout 120`. Used a separate project with loopback ports 23000/28080 to avoid the running development stack. |
| What worked | Both images built; frontend HTTP, API liveness, database health and matching CORS origin worked. PostgreSQL had no published port. The empty volume acquired one migration, two employees, one manager and two leave types. |
| What was not verified | A fresh clone using the default host ports, sign-in and end-to-end leave workflows. |
