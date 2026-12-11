# Production readiness checklist

A review of what this API needs before it can run in production, based on the code on `main`.
Items are grouped by area and ordered by priority within each group:

- **P0**: blocks a production launch (security hole or data exposure).
- **P1**: needed for a safe, operable first release.
- **P2**: should follow soon after launch.

`[x]` marks work done on this branch.

## 1. Secrets and configuration

- [ ] **P0: Move the JWT signing key out of source control.** `Jwt:Key` is committed in plain text in `appsettings.json`, so anyone with repo access can mint an Admin token. Load it from a secret store (Azure Key Vault, AWS Secrets Manager, Kubernetes secrets) and rotate the current key.
- [ ] **P0: Stop shipping demo users in migrations.** `DataSeeder` seeds 13 users through `HasData`, all sharing one password, including `admin@example.com` (Admin). Because `HasData` is part of the migrations, every environment, production included, gets a known admin login. Move demo data to a Development-only seeder and remove it from the migrations.
- [ ] **P0: Use a least-privilege database login.** The app connects as `sa`, with the password hardcoded in `docker-compose.yml`. Use an app login limited to read/write on its own schema, and a separate login for migrations.
- [ ] **P1: Fail fast on missing or weak config.** Validate options at startup (`ValidateOnStart`): reject a missing connection string, or a JWT key under 32 bytes, instead of failing on the first request.
- [ ] **P1: Run with a production environment.** `docker-compose.yml` sets `ASPNETCORE_ENVIRONMENT=Development`, which turns on Swagger. Add a production configuration.
- [ ] **P2: Settle the MediatR licence.** MediatR 14 is commercially licensed and no licence key is configured.

## 2. Infrastructure and deployment

- [ ] **P1: CI pipeline.** There is none. At minimum: build, test, dependency vulnerability scan (`dotnet list package --vulnerable`), and container image build and push.
- [ ] **P1: Run migrations as a deploy step.** `Database.Migrate()` runs on app startup with no retry. It crashes the API when SQL Server isn't ready yet, and it is unsafe with more than one replica. Use an EF migration bundle or a reviewed SQL script.
- [ ] **P1: Health checks.** Add `/health/live` and `/health/ready` (SQL Server and Redis) for the orchestrator and load balancer.
- [ ] **P1: Keep data stores off the public network.** Compose publishes SQL Server (1437) and Redis (6380) on the host. Redis has no password and no TLS, and SQL Server uses `TrustServerCertificate=true`. Use managed services or private networking, with authentication and TLS.
- [ ] **P1: TLS and reverse proxy.** The container serves plain HTTP while the app calls `UseHttpsRedirection`. Terminate TLS at a proxy or ingress, and configure forwarded headers and HSTS.
- [ ] **P1: Backups and restore.** Scheduled database backups, and a tested restore.
- [ ] **P2: Infrastructure as code** (Bicep, Terraform) for the database, cache, app hosting and secrets.
- [ ] **P2: Pin image and package versions.** `mssql/server:2022-latest` is unpinned. `Microsoft.Extensions.Caching.StackExchangeRedis` is 10.0.3 on a .NET 8 app; pin it to 8.x.
- [ ] **P2: Restart policies and resource limits** on containers.

## 3. Authentication and authorization

- [x] **P0: Team-scoped access control.** Only the list endpoints filtered by team. Any logged-in user could read, edit, move or delete another team's sprints and tasks by ID, and list another team's members with their emails. Registration is open, so that meant anyone. **Fixed on this branch:** `ITeamAccessGuard` lets Admins reach every team and Members only their own, on the board, update sprint, every task endpoint and the team member list. Another team's resources return 404 so their IDs aren't confirmed, and the access check runs before the member-list cache is read.
- [x] **P1: Validate the task assignee.** An assignee from another team was accepted, and an unknown assignee ID caused a 500. **Fixed on this branch:** a new assignee must belong to the sprint's team (400 otherwise). An existing assignee is left alone on edits, because the seed data already has tasks assigned outside their team.
- [ ] **P1: Rate-limit the auth endpoints.** Nothing limits `/api/auth/login` or `/api/auth/register`, so password guessing and sign-up spam are unthrottled. Use the built-in ASP.NET Core rate limiter, and consider lockout after repeated failures.
- [ ] **P1: Return 401 on bad credentials.** Login throws `UnauthorizedAccessException`, which the middleware maps to 403.
- [ ] **P1: Don't reveal which emails exist.**
  - Login skips bcrypt for an unknown email, so response time shows which emails exist. Verify against a dummy hash.
  - Register answers "already exists" (409), which also shows which emails are registered.
- [ ] **P1: Restrict CORS.** `AllowAnyOrigin` combined with a token stored in localStorage. Allow only the web app's origin.
- [ ] **P2: Shorter-lived tokens.** Tokens last 24 hours, with no refresh token and no way to revoke one. The role is baked into the token, so a demoted Admin keeps admin rights until it expires.
- [ ] **P2: Password policy.** Minimum 8 characters, but no maximum. bcrypt silently ignores everything past 72 bytes.
- [ ] **P2: Audit team membership changes.** `AddTeamMember` silently moves any user, Admins included, between teams.
- [ ] **P2: Make team scoping deny-by-default.** The fix above is called explicitly in each handler (ASP.NET Core's resource-based authorization pattern, since an attribute can't see the loaded resource). A new handler that forgets the call is unprotected. Add a backstop: EF Core global query filters by team, or a MediatR behaviour that every request must opt into or out of, checked by a test.

## 4. Error handling and API behaviour

- [ ] **P1: Stop mapping every `InvalidOperationException` to 409.** That includes EF and framework exceptions, and their messages are sent to the client. Use a dedicated conflict exception, and let anything unexpected become a 500 with a generic message.
- [ ] **P1: Return errors as RFC 7807 ProblemDetails**, with a trace ID the client can quote when reporting a problem.
- [ ] **P2: Security headers** (`X-Content-Type-Options`, `Referrer-Policy`, and so on), and `AllowedHosts` set to real host names instead of `*`.

## 5. Data integrity and resilience

- [ ] **P1: Optimistic concurrency.** Tasks and sprints have no `rowversion`, so when two people move the same card the last write wins.
- [ ] **P1: Make the cache fail open.** If Redis is down, team members and sprint lists return 500. Fall back to the database and log the failure.
- [ ] **P2: Handle the registration race.** Register checks the email, then inserts. A concurrent duplicate hits the unique index and becomes a 500.
- [ ] **P2: Pagination.** `GET /api/sprints` for an Admin loads every sprint with all its tasks.
- [ ] **P2: Fix sprint "active" on its last day.** A date-only end date is read as midnight, so a sprint shows as closed for its whole final day.
- [ ] **P2: Fix `GetTaskById` assignee name.** The assignee is never loaded, so `assigneeName` is always null.
- [ ] **P2: Use one clock for audit timestamps.** The interceptor uses `DateTime.UtcNow` and only hooks the async `SaveChanges`.

## 6. Observability

- [ ] **P1: Structured logging** with a request correlation ID, sent to a central log store.
- [ ] **P1: Metrics and tracing** (OpenTelemetry): request rate, error rate and latency, plus SQL and Redis dependency calls.
- [ ] **P2: Alerting** on error rate, latency and health-check failures.

## 7. Testing

- [x] **Unit test project.** None existed. This branch adds `TaskTrackingSystem.Application.Tests` (xUnit), covering the team access rules.
- [ ] **P1: Integration tests** against a real SQL Server (for example with Testcontainers), covering the endpoints end to end, including authorization.
- [ ] **P2: Run the tests in CI** as part of the pipeline above.

## Why team-scoped access control was the one hardening fix

- **It was the only P0 that was a live breach in normal use.** Anyone who registered could read and change every team's work and collect member emails.
- **It fits the timebox.** It stays in the application layer: no infrastructure, no migration, no new dependencies.
- **The intent was already documented.** The README and the Swagger description both say Members are limited to their own team, and the list endpoints already enforce it. So the fix completes an existing rule rather than inventing one.

The other P0s matter as much, but they are mostly configuration and deployment changes, which need the infrastructure in section 2 before they can be shown working.
