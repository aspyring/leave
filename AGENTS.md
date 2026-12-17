# Agent Instructions

## Project context

Before planning or implementing any task:

- Read `README.md` and `CODEX_CONTEXT.md`.
- Treat the README as the canonical requirements and system design specification.
- Respect all confirmed decisions D1–D49.
- Inspect the repository and Git status.
- Identify the relevant GitHub issue, requirements, business rules and QA scenarios.

## Documentation and MCP usage

- Use Context7 to verify version-specific library APIs when needed.
- Prefer Microsoft Learn for ASP.NET Core, C#, EF Core and security-related documentation.
- Use the official shadcn/ui registry when selecting UI components.
- Use Next.js DevTools for frontend runtime diagnostics when available.
- Use Playwright for browser-based verification when appropriate.
- Use GitHub MCP to retrieve issue requirements and dependencies when available.
- Prefer official documentation over third-party examples.
- Do not invent APIs, packages, configuration options or test results.

## Architecture constraints

- Maintain separate Next.js frontend and ASP.NET Core backend applications.
- Use direct browser-to-API communication.
- Do not introduce a forwarding layer, BFF or reverse proxy.
- Keep authentication, authorization, business rules and database access in ASP.NET Core.
- Preserve the confirmed layered architecture.
- Avoid unnecessary dependencies and abstractions.

## Development workflow

- Implement one meaningful task at a time.
- Preserve existing work and uncommitted user changes.
- Use incremental, independently verifiable changes.
- Complete infrastructure setup on main.
- Ask before creating branches, committing, pushing, merging or modifying GitHub issues.
- Do not implement future enhancement ideas without approval.

## Verification and ownership

- Run relevant builds and tests before claiming completion.
- Distinguish implemented, verified, incomplete and untested behaviour.
- Maintain requirement and QA traceability.
- Validate documentation links when modifying documentation.
- Never commit secrets, real credentials or personal data.
- Explain significant implementation choices so the candidate can understand and modify the code during the interview.