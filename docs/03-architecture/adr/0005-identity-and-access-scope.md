# ADR-0005: External IdP for identity, bank-owned access profiles for data scope

- Status: Accepted
- Date: 2026-12-15

## Context

The platform must authenticate staff and customers and authorise every request. The requirements:
- deny by default;
- never trust role or customer identifiers supplied by the frontend;
- never ship fake authentication that silently grants access;
- clearly separate development authentication from production identity-provider integration.

Banks already run an identity provider. The mapping of which branches a teller serves, or which customer a login belongs to, is bank data that changes independently of login credentials.

## Decision

**Authentication.** JwtBearer (`Banking.Platform.Identity/IdentityRegistration.cs`):
- `MapInboundClaims = false` and `NameClaimType = "sub"`. The role claim type comes from `Authentication:RoleClaimType` (default `role`).
- The fallback authorization policy requires an authenticated user, so every endpoint is protected unless it explicitly opts out. Only the health endpoints opt out.
- **Production and any non-Development/non-Testing environment:** `Authentication:Schemes:Bearer:Authority` must point to the bank's OIDC identity provider. **Startup fails** if it is missing. HTTPS metadata is required outside Development.
- **Development:** tokens are issued by `dotnet user-jwts` (issuer `dotnet-user-jwts`). Its signing key is held in the developer's user-secrets, never in the repository. The tokens are validated by the same JwtBearer handler (signature, issuer, audience, lifetime). There is no bypass, no "auto-login" and no header-based impersonation.
- **Tests:** a per-run random HMAC key (`backend/tests/Shared/TestJwt.cs`) configured through `PostConfigure`.

**Roles → permissions.**
- `CurrentUser.Roles` keeps only role claims in `PlatformRoles.All` (BankAdmin, BranchManager, Teller, Auditor, Customer). Unknown roles are ignored.
- Each module contributes role → permission grants via `IModulePermissionProvider`. `PermissionEvaluator` aggregates them.
- Every MediatR request must carry `[RequiresPermission]`. `AuthorizationBehavior` rejects requests without it (fail closed), and an architecture test enforces it.

**Data scope.** Scope comes from the bank-owned `identity.UserAccessProfiles` and `identity.UserBranchAssignments`, keyed by the token `sub`. It is never taken from request input or token claims.
- BankAdmin and Auditor have global scope.
- BranchManager and Teller see their assigned branches.
- Customer sees their linked `CustomerId`.
- A missing or inactive profile yields `UserAccessScope.None`.

Out-of-scope reads return 404 so that resource existence is not disclosed. Out-of-scope writes return 403.

**Frontend.**
- `environment.development.ts` uses `development-token` mode: a developer pastes a user-jwts token, which is kept in `sessionStorage`.
- Production builds use `oidc` mode (authorization code + PKCE), which is **planned but not implemented**. The development-token sign-in is refused in that mode.
- The UI hides navigation based on `/api/v1/me`, but that is cosmetic: the API is the only authority.

## Alternatives considered

| Option | Why rejected |
|---|---|
| ASP.NET Core Identity (local user store) | Duplicates the bank's IdP; password storage and MFA become our responsibility. |
| Branch/customer scope as token claims | Scope changes would need IdP changes and token refresh, and the IdP would become the owner of bank data. Allowed later as a cache only if validated against the profile. |
| Development "fake auth" handler | Forbidden by the brief; it risks shipping a bypass. |
| Cookie/BFF session for the SPA | Stronger against token theft. Deferred until OIDC integration and listed as a candidate there. |

## Consequences

Positive
- Production identity is fully delegated to the IdP, and authorization data is owned and auditable by the bank.
- The development path exercises the same validation code as production.

Negative
- Each request with a scoped query reads the access profile, which adds one indexed lookup.
- Profiles must be provisioned separately from IdP accounts. The joiner/mover/leaver process is not built yet.
- The development token is stored in `sessionStorage` and is therefore exposed to XSS within that tab. This is acceptable only for development.

## Follow-ups and revisit triggers

- Implement OIDC code + PKCE in the SPA, or a BFF, before any non-development deployment.
- Build administration and provisioning for access profiles, including audit of changes.
- Consider caching profiles once load requires it.
