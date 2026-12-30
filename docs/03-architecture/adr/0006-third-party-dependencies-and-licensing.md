# ADR-0006: Third-party dependencies and licensing policy

- Status: Accepted
- Date: 2026-12-15

## Context

Banking software is long-lived, and its licences and vulnerabilities are audited. Several popular .NET libraries changed to commercial licences in 2025: MediatR 13+, AutoMapper 15+, FluentAssertions 8+ and MassTransit 9+. Dependencies must be compatible with closed-source commercial use and patched promptly.

## Decision

1. Only permissive licences (MIT, Apache-2.0, BSD, 0BSD) or Microsoft's own packages, without separate commercial terms.
2. All .NET versions are pinned centrally (`Directory.Packages.props`, `ManagePackageVersionsCentrally`) with **transitive pinning** enabled.
3. **NuGetAudit** is on for direct and transitive packages (`NuGetAuditMode=all`, `NuGetAuditLevel=low`). With `TreatWarningsAsErrors`, any known advisory fails the build.
4. A vulnerable transitive package is fixed by an explicit pin with a comment naming the advisory. The current pin is `Microsoft.Bcl.Cryptography` 10.0.16 for CVE-2026-128145 / GHSA-jhxf-6qff-p2jg, pulled in via Microsoft.Data.SqlClient → Microsoft.IdentityModel.Tokens. Remove the pin once direct dependencies move past it.
5. Frontend: `npm audit --audit-level=high` runs in CI. Dependabot covers NuGet, npm, GitHub Actions and Docker base images.
6. Adding a package requires updating this table and checking its licence and maintenance status.

### .NET packages (as pinned)

| Package | Version | Licence | Use |
|---|---|---|---|
| MediatR | 12.5.0 | Apache-2.0 | CQRS dispatch (ADR-0003) |
| FluentValidation (+ DependencyInjectionExtensions) | 12.2.0 | Apache-2.0 | Request validation |
| Microsoft.Extensions.* (DI, Logging, Configuration, Hosting, Options abstractions) | 10.0.16 | MIT | Platform abstractions |
| Microsoft.EntityFrameworkCore (+ Relational, SqlServer, Design) | 10.0.16 | MIT | Persistence and migrations |
| Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore | 10.0.16 | MIT | Readiness checks |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 | MIT | Token validation |
| Microsoft.AspNetCore.OpenApi | 10.0.16 | MIT | OpenAPI document |
| Asp.Versioning.Mvc / .Mvc.ApiExplorer / .OpenApi | 10.2.1 | MIT | URL-segment API versioning |
| Scalar.AspNetCore | 3.5.0 | MIT | API reference UI (Development only) |
| Serilog.AspNetCore | 10.0.0 | Apache-2.0 | Structured logging |
| Serilog.Settings.Configuration | 10.0.1 | Apache-2.0 | Logging configuration |
| Serilog.Sinks.Console | 6.1.1 | Apache-2.0 | Console sink |
| Serilog.Formatting.Compact | 3.0.0 | Apache-2.0 | JSON log format |
| OpenTelemetry.Extensions.Hosting, .Exporter.OpenTelemetryProtocol | 1.22.0 | Apache-2.0 | Traces and metrics |
| OpenTelemetry.Instrumentation.AspNetCore / .Http / .SqlClient / .Runtime | 1.21.0 | Apache-2.0 | Instrumentation |
| Microsoft.Bcl.Cryptography | 10.0.16 | MIT | Security pin (see above) |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT | Test host |
| xunit.v3 | 4.0.4 | Apache-2.0 | Test framework |
| xunit.runner.visualstudio | 4.0.2 | Apache-2.0 | IDE discovery |
| Microsoft.Testing.Extensions.CodeCoverage | 18.12.0 | Microsoft software licence (free to use, not open source) | Coverage |
| Shouldly | 4.3.0 | BSD-3-Clause | Assertions |
| NSubstitute | 6.2.0 | BSD-3-Clause | Test doubles |
| NetArchTest.Rules | 1.3.2 | MIT | Architecture tests |
| Testcontainers.MsSql | 4.17.0 | MIT | SQL Server for integration tests |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | In-memory API tests |
| dotnet-ef (local tool) | 10.0.16 | MIT | Migrations |

### Frontend packages (`frontend/package.json`)

| Package | Range | Licence |
|---|---|---|
| react, react-dom | ^19.3 | MIT |
| react-router | ^8.5 | MIT |
| @tanstack/react-query | ^5.108 | MIT |
| vite, @vitejs/plugin-react | ^8.4, ^6.3 | MIT |
| typescript | ^6.0 | Apache-2.0 |
| vitest | ^5.1 | MIT |
| @testing-library/react, user-event, jest-dom | ^16.3, ^14.6, ^8.0 | MIT |
| jsdom | ^31.3 | MIT |
| eslint, @eslint/js, typescript-eslint, eslint-plugin-react-hooks, eslint-plugin-react-refresh, globals | ^10, ^10, ^8.76, ^7.1, ^0.5, ^17 | MIT |
| prettier | ^3.10 | MIT |

### Rejected

| Package | Reason |
|---|---|
| MediatR 13+ | Commercial licence (ADR-0003) |
| AutoMapper 15+ | Commercial licence; mapping is hand-written (ADR-0008). Mapster (MIT) is the approved fallback. |
| FluentAssertions 8+ | Commercial licence; Shouldly is used instead |
| Moq | Past controversy over telemetry in 4.20 (SponsorLink); NSubstitute is used instead |
| coverlet | Collector targets VSTest; Microsoft.Testing.Platform needs the MTP coverage extension (ADR-0007) |
| MassTransit 9+ | Commercial licence; not needed yet (ADR-0004) |

## Alternatives considered

- **Floating versions or per-project versions.** Rejected: neither is reproducible nor auditable.
- **Allow commercial packages case by case without an ADR.** Rejected: licence costs and terms need an explicit owner.

## Consequences

Positive
- Reproducible builds, an auditable licence inventory, and vulnerable packages that block CI.

Negative
- A new advisory can break an unrelated build until it is patched or pinned. This is intended, but it needs a quick-response owner.
- Transitive pins must be reviewed and removed when no longer needed.
- Licences are recorded manually; there is no automated licence scanner yet.

## Follow-ups and revisit triggers

- Add automated licence scanning and an SBOM (e.g. CycloneDX) to CI.
- Re-check this table on every major version bump.
