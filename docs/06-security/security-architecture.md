# Security architecture

**Audience:** security reviewers and engineers. **Scope:** the initialized platform (host, platform services,
Account Management, React UI). Each control is marked **Implemented**, **Partial** or **Planned**.

Related: [threat model](threat-model.md) · [authorization matrix](authorization-matrix.md) ·
[API conventions](../05-api/api-conventions.md) · [database design](../04-database/database-design.md#7-security-of-the-database)

## 1. Principles

1. **Deny by default.** Every endpoint requires an authenticated user (fallback policy); every application request
   must declare a permission or it is rejected; a user without an access profile has no data.
2. **The server is the only authority.** The UI hides what the user can't do, but never decides. Role, customer and
   branch identifiers supplied by a client are never trusted: roles come from the validated token, and data scope
   comes from the bank-owned `identity` schema keyed by the token's `sub`.
3. **Fail closed.** Missing integrations throw `DependencyUnavailableException` (503) instead of approving;
   production startup fails without an identity provider authority; synthetic adapters refuse to start outside
   Development/Testing.
4. **Least privilege** for roles (no wildcard permissions), database principals and containers (non-root).
5. **Minimise sensitive data** in responses, logs, traces, events and audit.

## 2. Request security pipeline

```mermaid
flowchart LR
    C[Client] --> FH[Forwarded headers]
    FH --> CO[Correlation id<br/>validated]
    CO --> EX[Exception handler<br/>problem details]
    EX --> HS[HSTS / HTTPS redirect]
    HS --> SH[Security headers]
    SH --> CORS[CORS allow-list]
    CORS --> AN[JWT bearer<br/>authentication]
    AN --> RL[Rate limiter<br/>per sub / IP]
    RL --> AZ[Authorization<br/>fallback: authenticated]
    AZ --> CTRL[Controller]
    CTRL --> MP{{MediatR pipeline}}
    MP --> L[Logging] --> P[Performance] --> AU[Audit] --> PERM[Permission check<br/>RequiresPermission] --> V[Validation] --> H[Handler<br/>data-scope check]
    H --> DB[(SQL Server)]
```

Audit wraps the permission check, so **denied** attempts are recorded too.

## 3. Authentication

### 3.1 Production: external OIDC identity provider (required)

| Aspect | Design | Status |
|---|---|---|
| Token type | OAuth 2.0 / OIDC access token (JWT) from the bank's identity provider (e.g. Microsoft Entra ID, Keycloak, Ping) | Implemented: JwtBearer validation |
| Configuration | `Authentication:Schemes:Bearer:Authority` and audience. Outside Development and Testing, **startup fails** if `Authority` is empty | Implemented |
| Validation | Signature (keys from the authority's metadata), issuer, audience, lifetime with 1-minute clock skew; `RequireHttpsMetadata` outside Development | Implemented |
| Claims | `MapInboundClaims = false`; name = `sub`; roles from the configurable `Authentication:RoleClaimType` (default `role`). Only the five platform roles are honoured; any other role value is ignored | Implemented |
| UI login | Authorization Code + PKCE in the SPA (or a BFF), tokens kept in memory, silent renew | **Planned**: production build has `auth.mode = 'oidc'` but no OIDC client yet, so it offers no sign-in |
| MFA, step-up, session policies | Delegated to the identity provider | Planned (IdP configuration) |

### 3.2 Development: `dotnet user-jwts` (no bypass)

- Tokens are created with `dotnet user-jwts create --project backend/src/Host/BankingPlatform.Api --name dev-teller --role Teller`.
  The signing key lives in this machine's **user secrets**, never in the repository. The API validates these
  tokens with the **same JwtBearer handler** as in production (issuer `dotnet-user-jwts`, audiences
  `http://localhost:5080`, `https://localhost:7080`).
- There is **no fake authentication**: no "dev user" header, no auto-login, no `AllowAnonymous` shortcut. Without a
  valid token every `/api` call returns 401.
- The token only proves identity and roles. Data scope still requires an access profile; Development seeds profiles
  for `dev-admin`, `dev-auditor`, `dev-manager` (BR001), `dev-teller` (BR001) and `dev-customer` (one synthetic
  customer). A token for any other `sub` sees no data.
- In the UI's development build, the sign-in page accepts a pasted token and stores it in **sessionStorage**
  (cleared when the tab closes). The production build refuses development tokens.
- Tests use a per-run random HMAC key (`TestJwt`) and the `Testing` environment; nothing is shared with
  Development.

| | Development | Production |
|---|---|---|
| Token issuer | `dotnet user-jwts` (local key in user secrets) | Bank's OIDC identity provider |
| Key management | Per-developer, local | IdP-managed, rotated, published via JWKS |
| Roles | Chosen at token creation (`--role`) | Assigned in the IdP (groups → roles) |
| Data scope | `identity.UserAccessProfiles` seeded from `Identity:DevelopmentProfiles` | `identity.UserAccessProfiles` maintained by the bank's provisioning process (admin API **planned**) |
| UI token storage | sessionStorage (pasted) | In memory via OIDC client / BFF (**planned**) |
| HTTPS metadata | Not required | Required |

## 4. Authorization

Two layers, both server-side:

1. **Permission (what):** `AuthorizationBehavior` reads `[RequiresPermission("accounts.read")]` from the request
   type. Missing attribute ⇒ `InvalidOperationException` (and an architecture test fails the build). The
   `PermissionEvaluator` aggregates role → permission grants contributed by each module's
   `IModulePermissionProvider`; a role without an explicit grant is denied. Failure ⇒ 403.
2. **Data scope (which records):** `ICurrentUser.GetAccessScopeAsync` loads the caller's `UserAccessProfile` by
   `sub`:
   - `BankAdmin`, `Auditor` ⇒ global scope;
   - `BranchManager`, `Teller` ⇒ the profile's branch assignments;
   - `Customer` ⇒ the profile's `CustomerId`;
   - no profile or inactive profile ⇒ **no scope**.

   Queries filter in SQL (`AccountQueries`); single-resource reads return **404 for out-of-scope records** (no
   existence probing); writes outside scope return 403 (e.g. a teller opening an account at another branch).
   Client filters (`branchCode`, `customerId`) can only narrow the scope.
3. **Business controls:** maker-checker (the activating user must differ from the requester) is enforced in the
   `BankAccount` aggregate. **Partial:** the activation use case and endpoint are not implemented yet.

The full matrix is in [authorization-matrix.md](authorization-matrix.md).

## 5. Audit

| Aspect | Implementation | Status |
|---|---|---|
| What | Every command: Succeeded / Failed (exception type) / Denied. Every query that is denied (403) | Implemented (`AuditBehavior`) |
| Fields | action, module, outcome, actor `sub`, resource id, correlation id, UTC time, failure reason | Implemented |
| Store | `audit.AuditEntries` via its own `DbContext` and scope (`DatabaseAuditTrail`) | Implemented |
| Integrity | App principal has INSERT only, UPDATE/DELETE denied (template) | Implemented (template); tamper-evidence (hash chain, WORM export) **planned** |
| Atomicity | Audit write is **not** in the business transaction; a failed audit write is logged at Critical and not rethrown | Known limitation (see threat model) |
| Successful reads | Not audited generically; sensitive-read auditing is a per-use-case decision | Planned per use case |

## 6. Sensitive data handling

| Data | Rule | Where enforced |
|---|---|---|
| Passwords | Never handled by the platform (IdP) | Architecture |
| Access / refresh tokens | Never logged; `Authorization` header not logged; UI sends the token only to the API base URL | Serilog request logging (path, status, `sub`, endpoint only); `frontend/src/core/http/httpClient.ts` |
| Full account number | Only in `GET /accounts/{id}` for in-scope callers. Lists, create responses, logs, events and `ToString()` use the masked form | DTOs, `AccountIdentifier`, integration events, `SensitiveDataMasker` |
| Personal data | Not stored in Account Management beyond `CustomerId` (pseudonymous). Logs carry `sub` only | Logging enrichment |
| Query strings | Not part of the logged request path; OpenTelemetry ASP.NET Core instrumentation redacts query values by default | Observability |
| Error details | Unexpected exceptions return a generic 500 with correlation id; stack traces are never returned | `GlobalExceptionHandler` |
| Health | No exception details in health responses | `WriteHealthResponse` |

## 7. Transport, browser and abuse controls

| Control | Status |
|---|---|
| HTTPS redirect; HSTS (365 days, include subdomains) outside Development | Implemented |
| Security headers (nosniff, frame DENY, no-referrer, Permissions-Policy, COOP/CORP, strict CSP for API responses, `no-store` on `/api`), Kestrel `Server` header removed | Implemented |
| UI nginx: CSP `script-src 'self'`, frame-ancestors none, no-store for `index.html` | Implemented (container config, not yet run locally) |
| CORS allow-list from configuration (empty by default) | Implemented |
| Rate limiting: fixed window per `sub` (or IP), read 300/min, write 60/min, 429 problem details | Implemented, **in-memory per instance** |
| Forwarded headers (X-Forwarded-For/Proto) | Implemented, but `KnownProxies`/`KnownNetworks` **must be configured per environment** |
| Correlation id format validation (log injection) | Implemented |
| Request size limits | Kestrel defaults (30 MB); a lower API limit is **planned** |

## 8. Secrets and configuration

- No secret, connection string or signing key is committed. `appsettings.json` has no connection string; the API fails
  fast if it is missing.
- Development: `dotnet user-secrets` (connection string, user-jwts key). Docker compose: `.env` (git-ignored,
  `.env.example` contains placeholders only); the user-jwts secrets folder is mounted read-only.
- Production (**planned**): a managed secret store (e.g. Azure Key Vault / HashiCorp Vault) and managed identity for SQL.
- CI secret scanning with gitleaks on full history; `.gitignore` excludes `.env*`, `*.pfx`, `*.key`, `secrets.json`.

## 9. Fail-closed integrations

| Integration | Default (all environments) | Development/Testing | Guard |
|---|---|---|---|
| Customer eligibility (Customer Management) | `Unavailable` ⇒ 503 | `Synthetic`: an allow-list of synthetic customer ids | `AccountManagementModule` throws at startup if `Synthetic` is configured elsewhere |
| Balance provider (ledger) | `Unavailable` ⇒ 503 | `Synthetic`: deterministic values, `source: "synthetic"` | Same |

## 10. Supply chain and platform

| Control | Status |
|---|---|
| Central package management with transitive pinning; NuGetAudit (all, low) + `TreatWarningsAsErrors` | Implemented |
| Licence review: commercial packages avoided (MediatR pinned to Apache-2.0 12.5.0; no AutoMapper/FluentAssertions) | Implemented |
| Security pin `Microsoft.Bcl.Cryptography` 10.0.16 (CVE-2026-128145) | Implemented |
| `npm audit --audit-level=high`, Dependabot (NuGet, npm, Actions, Docker) | Implemented (CI config) |
| Containers: chiseled non-root API image, nginx-unprivileged UI | Implemented (not built locally: no Docker) |
| SAST: .NET analyzers at `latest` level; SonarQube workflow gated by `SONAR_ENABLED` | Implemented / ready |
| Action pinning by commit SHA, image signing, SBOM | Planned |
| **Local runtime:** the developer machine has .NET runtime **10.0.9**, affected by CVE-2026-128145. Use ≥ **10.0.16** everywhere (container images track 10.0 patches) | Action required |
