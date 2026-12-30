# API conventions

**Audience:** API consumers and backend engineers. Applies to every module's HTTP surface. The machine-readable
contract is [openapi.yaml](openapi.yaml) (OpenAPI 3.1, generated from the running API).

## Implemented endpoints (v1)

| Method | Path | Permission | Success | Notes |
|---|---|---|---|---|
| GET | `/api/v1/me` | authenticated | 200 `CurrentUserResponse` | Caller's subject, roles, permissions and data scope as the server sees them. For UI navigation only. |
| GET | `/api/v1/accounts` | `accounts.read` | 200 `PagedResult<AccountSummaryDto>` | Query: `status`, `branchCode`, `customerId`, `page`, `pageSize`. Filters narrow the caller's scope; they never widen it. |
| GET | `/api/v1/accounts/{accountId}` | `accounts.read` | 200 `AccountDetailsDto` | Full account number + status history. 404 when missing **or out of scope**. |
| GET | `/api/v1/accounts/{accountId}/balance` | `accounts.balance.read` | 200 `AccountBalanceDto` | `source` tells where the figure came from (`synthetic` in Development). 503 when no balance provider is configured. |
| POST | `/api/v1/accounts` | `accounts.create` | 201 `CreateAccountResult` + `Location` | Opens an account in `PendingApproval`. |
| GET | `/health/live`, `/health/ready` | anonymous | 200 / 503 | Not versioned, not rate limited. Readiness checks every module database. |

Not implemented yet (domain logic exists, no endpoints): activate, reject, freeze, unfreeze, close.

## Resource naming and URLs

- `/api/v{version}/{module-resource}` with plural, kebab-case nouns (`/accounts`, `/accounts/{accountId}/balance`).
- Identifiers in URLs are opaque GUIDs (`AccountId`), **never** account numbers or customer data, so they don't
  leak into logs, proxies or browser history.
- Each module owns its route prefix; controllers live in the module's `Presentation` project and are added as
  application parts only when the module is enabled.

## Versioning

- `Asp.Versioning` with `UrlSegmentApiVersionReader`: `/api/v1/...`. There is no default version
  (`AssumeDefaultVersionWhenUnspecified = false`), so a request must name one.
- `ReportApiVersions = true`: responses carry `api-supported-versions`.
- Breaking changes require a new version (`v2`) side by side. Additive changes (new optional fields, new endpoints)
  stay in the current version. Clients must ignore unknown fields.
- One OpenAPI document per version (`/openapi/v1.json`).

## Requests and responses

- `application/json`, UTF-8, camelCase property names.
- **Enums are strings** (`JsonStringEnumConverter`), e.g. `"status": "PendingApproval"`; query parameters accept
  the same names (`?status=Active`).
- Timestamps are ISO 8601 with offset, always UTC (`2026-01-15T09:00:00+00:00`), properties suffixed `Utc`.
- Money is a decimal number with the ISO 4217 currency alongside; never a float in domain logic. (The generated
  OpenAPI shows numeric fields as `number | string` because ASP.NET Core accepts numbers in string form on input.)
- Validation lives in FluentValidation validators in the Application layer, not in data annotations on request
  records.
- Creation returns **201** with a `Location` header (`/api/v1/accounts/{id}`) and a minimal body.

### Account numbers: masked vs full

| Where | Form |
|---|---|
| `GET /accounts` list items, `POST /accounts` result | `maskedAccountNumber`: `********0107` |
| `GET /accounts/{id}` (in-scope caller with `accounts.read`) | `accountNumber`: full 12 digits |
| Logs, traces, audit, integration events | never present (`BankAccount.ToString()` returns the masked form; `SensitiveDataMasker` for other values) |

## Pagination

- `page` (1-based, ≥ 1) and `pageSize` (default **20**, max **100**; `Paging.DefaultPageSize` / `Paging.MaxPageSize`).
  Out-of-range values return 400.
- Response envelope: `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 42, "totalPages": 3 }`.
- A caller with no data scope gets an empty page, not an error.

## Errors: RFC 9457 problem details

Every error body is `application/problem+json`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Resource not found",
  "status": 404,
  "detail": "Account '…' was not found.",
  "code": "not_found",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "correlationId": "4bf92f3577b34da6a3ce929d0e0e4736"
}
```

- `code`: stable, machine-readable error code. Clients branch on `code`, never on `title`/`detail` text.
- `traceId`: W3C trace id (OpenTelemetry). `correlationId`: see below. Quote either when reporting a problem.
- `instance` is removed. Unexpected exceptions return a generic 500: stack traces and exception messages are
  never returned; they are logged server-side.

| Status | When | `code` | Source |
|---|---|---|---|
| 400 | Validation failed; body has `errors: { field: [messages] }` | `validation_failed` | `ValidationException` (pipeline `ValidationBehavior`) |
| 400 | Unreadable body / binding failure | `bad_request` (or ASP.NET default) | `BadHttpRequestException`, `[ApiController]` model state |
| 401 | Missing, invalid or expired bearer token | (none) | JwtBearer challenge, rendered as problem details by status-code pages |
| 403 | Authenticated but lacking the permission, or acting outside one's scope on a **write** (e.g. teller opening an account at another branch) | `forbidden` | `ForbiddenAccessException` (`AuthorizationBehavior`, handlers) |
| 404 | Resource missing **or outside the caller's read scope** (no existence probing) | `not_found` | `NotFoundException` |
| 409 | Optimistic-concurrency conflict (stale rowversion) | `conflict` (default; a specific code may be supplied) | `ConflictException(code)` |
| 422 | Business rule violated | domain code, e.g. `account.customer_not_eligible`, `account.account_type_not_found` | `DomainException(code)` |
| 429 | Rate limit exceeded (`Retry-After` header set) | `rate_limited` | rate limiter `OnRejected` |
| 503 | A required dependency is not configured or unavailable (fail closed) | `dependency_unavailable` | `DependencyUnavailableException` |
| 500 | Anything unexpected | `internal_error` | fallback |

## Correlation

- Request header `X-Correlation-ID` is honoured only if it matches `^[A-Za-z0-9\-_.]{8,64}$`; otherwise it is
  ignored (log-injection protection) and the W3C trace id is used.
- The effective id is echoed on every response (`X-Correlation-ID`), pushed into every log line, stored on outbox
  messages and audit entries, and returned in problem details.

## Authentication and authorization (summary)

- `Authorization: Bearer <JWT>` on every `/api` call. All endpoints require an authenticated user by default
  (fallback policy); only health checks (and, when enabled, OpenAPI/Scalar) are anonymous.
- Each MediatR request declares exactly one `[RequiresPermission]`; requests without it are rejected at runtime and by
  architecture tests. Data scope is applied in handlers and queries.
- Details: [security architecture](../06-security/security-architecture.md),
  [authorization matrix](../06-security/authorization-matrix.md).

## Rate limiting

Fixed window of one minute, partitioned per caller and per verb class:

| Partition key | Limit (default) | Config |
|---|---|---|
| `r:{sub}` (GET/HEAD/OPTIONS) | 300 / minute | `RateLimiting:ReadPermitsPerMinute` |
| `w:{sub}` (other methods) | 60 / minute | `RateLimiting:WritePermitsPerMinute` |

Anonymous requests are partitioned by remote IP. The limiter runs after authentication, so authenticated callers
are limited by `sub`. Limits are **in-memory per instance**. Health endpoints are excluded.

## Caching and headers

- `/api` responses: `Cache-Control: no-store`, `Pragma: no-cache`.
- Security headers on every response: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
  `Referrer-Policy: no-referrer`, `Permissions-Policy`, `Cross-Origin-Opener-Policy` / `-Resource-Policy: same-origin`,
  `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` (relaxed for `/scalar` only). HSTS outside
  Development. No `Server` header.
- CORS: only origins in `Cors:AllowedOrigins` (Development: `http://localhost:4200`); allowed headers
  `Authorization`, `Content-Type`, `If-Match`, `X-Correlation-ID`; exposed `X-Correlation-ID`, `Location`, `ETag`.
  The UI normally uses a same-origin proxy (Vite dev-server proxy, nginx), so CORS is a fallback.

## Idempotency and concurrency (planned)

- **Not implemented:** `Idempotency-Key` for POST. Until it exists, clients must not blindly retry
  `POST /accounts` after a timeout; they should list the customer's accounts first. Required before any money
  movement module.
- **Not implemented:** `ETag` / `If-Match` on updates. The database rowversion already detects conflicts (409);
  exposing it as an ETag is planned with the first update endpoint.

## OpenAPI

- Served at `/openapi/v1.json` and browsable at `/scalar` **only when `OpenApi:Enabled=true`** (on in
  `appsettings.Development.json`, off by default). The document declares the `Bearer` security scheme.
- `docs/05-api/openapi.yaml` is a **generated snapshot**. Do not edit it by hand. To regenerate it:

  ```bash
  cd backend
  # 1. Run the API in Development (OpenApi:Enabled is true there), with a reachable database
  dotnet user-secrets set "ConnectionStrings:BankingPlatform" "<your dev connection string>" --project src/Host/BankingPlatform.Api
  dotnet run --project src/Host/BankingPlatform.Api --launch-profile http

  # 2. Fetch the document and convert it to YAML
  curl -s http://localhost:5080/openapi/v1.json -o openapi.json
  python -c "import json,yaml; d=json.load(open('openapi.json')); \
    open('docs/05-api/openapi.yaml','w').write(yaml.safe_dump(d, sort_keys=False, allow_unicode=True, width=120))"
  ```

  Keep the two-line header comment at the top of the file. Review the diff: every change to the snapshot is a
  contract change and needs a version decision (see Versioning).
