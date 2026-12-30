# Threat model

**Audience:** security reviewers, architects. **Method:** STRIDE over the data flows of the initialized system.
**Last reviewed:** 2026-12-15, at platform initialization (Account Management read/create only). Revisit when
lifecycle endpoints, Customer Management, or any money movement are added.

## 1. System and trust boundaries

```mermaid
flowchart LR
    subgraph Internet["Untrusted: browser / client"]
        U[User agent<br/>React SPA]
    end
    subgraph Edge["Boundary 1: reverse proxy"]
        RP[nginx / ingress<br/>TLS termination]
    end
    subgraph App["Boundary 2: API process (modular monolith)"]
        API[ASP.NET Core host<br/>authN, authZ, pipeline]
        OB[Outbox processor]
    end
    subgraph Data["Boundary 3: SQL Server"]
        ID[(identity)]
        AC[(account)]
        AU[(audit)]
    end
    IDP[OIDC identity provider<br/>external, trusted for identity]
    EXT[Customer / ledger systems<br/>planned, fail closed today]

    U -- HTTPS + bearer token --> RP --> API
    U -. OIDC login (planned) .-> IDP
    API -- JWKS / metadata --> IDP
    API --> ID & AC & AU
    OB --> AC
    API -. contracts (planned) .-> EXT
```

**Assets:** account records and full account numbers; customer-to-account links; access profiles (who can see
what); audit trail integrity; availability of account services; signing keys and connection strings.

**Actors:** anonymous internet user; authenticated customer; branch staff (teller, manager); privileged staff
(admin, auditor); malicious insider; compromised dependency or CI pipeline.

## 2. STRIDE analysis

Status: ✅ implemented · 🟡 partial · ⏳ planned.

| # | Threat | Category | Mitigation | Status |
|---|---|---|---|---|
| S1 | Forged or tampered JWT | Spoofing | JwtBearer validates signature, issuer, audience and lifetime; `MapInboundClaims=false`; tests cover missing, malformed and foreign-key-signed tokens and unknown role claims (no dedicated expired-token test yet) | ✅ |
| S2 | Development auth reaching production | Spoofing | Startup fails outside Development/Testing without an `Authority`; no bypass code path; user-jwts key only in local user secrets; UI production build refuses dev tokens | ✅ |
| S3 | Client claims another role, customer or branch (body/query/header) | Spoofing / EoP | Roles only from the validated token (filtered to known roles); scope only from `identity` profile by `sub`; query filters narrow only | ✅ |
| S4 | Stolen bearer token replayed | Spoofing | Short token lifetime (IdP), HTTPS, `no-store`, token sent only to the API origin | 🟡 dev token in sessionStorage is exposed to XSS; production in-memory OIDC/BFF ⏳ |
| T1 | Concurrent updates overwrite each other | Tampering | `rowversion` optimistic concurrency → 409 | ✅ |
| T2 | Direct DB tampering with account state | Tampering | Check constraints; least-privilege principal (no DELETE, no DDL) | 🟡 template only; RLS/encryption ⏳ |
| T3 | Audit records altered or deleted | Tampering / Repudiation | App principal INSERT only, UPDATE/DELETE denied | 🟡 hash chaining / WORM export ⏳ |
| T4 | Unregistered type injected into the outbox and deserialized | Tampering | `IntegrationEventTypeRegistry` allow-list of contract assemblies | ✅ |
| T5 | Log injection through headers | Tampering | Correlation id regex `^[A-Za-z0-9\-_.]{8,64}$`; structured logging | ✅ |
| R1 | User denies opening an account | Repudiation | `RequestedBy` + status history `ChangedBy`; audit entry with actor, correlation id | ✅ |
| R2 | Failed/denied attempts not traceable | Repudiation | `AuditBehavior` records Failed and Denied outcomes | ✅ |
| R3 | Audit write lost while business change committed | Repudiation | Separate scope; failure logged at **Critical** for alerting | 🟡 not atomic (see residual risks) |
| I1 | Enumerating other customers' accounts (IDOR) | Info disclosure | SQL-level scope filter; out-of-scope reads return 404; GUID ids | ✅ |
| I2 | Full account numbers leaking | Info disclosure | Masked in lists/create/logs/events/`ToString()`; full only on detail endpoint | ✅ |
| I3 | Error details leaking internals | Info disclosure | Generic 500 with correlation id; health without exception details | ✅ |
| I4 | Tokens/PII in logs or traces | Info disclosure | Request logging records path, status, `sub`; no headers or bodies; OTel query redaction | ✅ |
| I5 | Secrets committed | Info disclosure | No secrets in config; `.gitignore`; gitleaks in CI | ✅ (CI) |
| I6 | API docs exposing the attack surface | Info disclosure | OpenAPI/Scalar only when `OpenApi:Enabled` (Development) | ✅ |
| I7 | Clickjacking / MIME sniffing / referrer leaks | Info disclosure | Security headers, CSP, frame DENY | ✅ |
| D1 | Request flooding by an authenticated user | DoS | Partitioned fixed-window limiter (300 reads / 60 writes per minute) | 🟡 per instance, in memory |
| D2 | Large or slow requests | DoS | Kestrel defaults; page size max 100; SQL command timeout 30 s | 🟡 explicit body limits ⏳ |
| D3 | Dependency outage cascades | DoS | Retry on transient SQL errors; integrations fail fast with 503; readiness probe | ✅ |
| E1 | Request without a permission check | EoP | `[RequiresPermission]` mandatory at runtime + architecture test over all requests | ✅ |
| E2 | Teller acting at another branch | EoP | Branch scope check in handler → 403 | ✅ |
| E3 | One person opens and approves an account | EoP | Maker-checker in the aggregate | 🟡 activation use case ⏳ |
| E4 | Synthetic adapters enabled in production | EoP | Startup guard: Synthetic only in Development/Testing | ✅ |
| E5 | Inactive or removed staff keeps access via a valid token | EoP | Inactive/missing profile ⇒ no scope (checked every request) | ✅ (role revocation itself depends on IdP token lifetime) |
| E6 | Spoofed client IP via `X-Forwarded-For` (rate-limit evasion) | EoP / DoS | Forwarded headers processed | 🟡 `KnownProxies`/`KnownNetworks` must be configured per environment |
| E7 | Vulnerable dependency or runtime | EoP | NuGetAudit as error, `npm audit`, Dependabot, security pin for `Microsoft.Bcl.Cryptography` | 🟡 local runtime 10.0.9 vulnerable (see below) |

## 3. Residual risks and required follow-ups

| Risk | Impact | Recommendation | Owner phase |
|---|---|---|---|
| **Dev token in sessionStorage** | XSS in the dev UI could steal a dev token | Acceptable for local development only. Production: OIDC Authorization Code + PKCE with in-memory tokens, or a BFF with HttpOnly cookies | Before first non-dev deployment |
| **Outbox processor is single-instance** | Two API instances could publish the same message twice | Add `UPDLOCK, READPAST` claiming or a leader lease; consumers must be idempotent by message id | Before horizontal scaling |
| **Audit not atomic with business writes** | A committed change may lack its audit row if the audit DB write fails | Alert on Critical log; consider writing audit records to the module's outbox in the same transaction | Before go-live |
| **No idempotency keys** | Client retries of `POST /accounts` can open duplicate accounts | `Idempotency-Key` header with a stored response; required before any money movement | Next Account Management increment |
| **Rate limiter in memory per instance** | Limits multiply with instance count; reset on restart | Distributed limiter (Redis) or gateway/WAF limits | Before horizontal scaling |
| **Forwarded headers trust** | Without known proxies, client IP may be unreliable or spoofable | Configure `KnownProxies`/`KnownNetworks` (or `ForwardedHeaders` from the ingress) per environment | Deployment |
| **Local .NET runtime 10.0.9 (CVE-2026-128145)** | Development machine runs a vulnerable runtime | Install .NET runtime/SDK with runtime ≥ 10.0.16. Container images pull patched 10.0 tags | Now |
| **No production identity integration in UI** | Production UI cannot sign in | Implement OIDC client (or BFF) | Before first non-dev deployment |
| **Access profile administration** | Profiles can only be seeded (dev) or changed by SQL | Admin API with maker-checker and audit | Planned identity work |
| **Successful sensitive reads not audited** | Viewing a full account number leaves no audit trail | Audit `GetAccountByIdQuery` success (it is already `IAuditableRequest`) if policy requires | Policy decision |
| **No encryption of account numbers at rest beyond TDE** | DB-level read exposes numbers | Always Encrypted / tokenisation evaluation | Planned |
| **Containers and compose not verified locally** | Image build issues found late | CI builds both images on every change | CI |
