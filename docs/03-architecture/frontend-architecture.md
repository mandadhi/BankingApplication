# Frontend architecture

Application: `frontend/`. React 19 with TypeScript (strict), built with Vite. Routing uses React Router (data router,
lazy routes), server state uses TanStack Query, and component styles use CSS Modules. Unit and component tests run on
Vitest with jsdom and Testing Library. Supported Node versions: 22.22+ or 24 (`engines` in `package.json`;
`frontend/.nvmrc` pins 24).

The UI follows a **modular architecture** that mirrors the backend: each business capability is a self-contained
module under `src/modules/<name>`. The application shell composes modules from a single description each module
exports (`FeatureModule`); it never reaches into a module's folders.

## Structure

```text
frontend/src/
  main.tsx                 entry: global styles, global error listeners, <App />
  app/                     composition root; nothing imports from here
    App.tsx                AppProviders + RouterProvider
    modules.ts             the enabled feature modules (the only place a module is registered)
    providers/             AppProviders (QueryClientProvider)
    router/                routes.tsx (route tree built from modules), router.ts, useRouteHandles.ts (breadcrumbs, title)
    layouts/               RootLayout (title, toasts), MainLayout (sidebar, header, breadcrumbs), AuthLayout, Toasts
    pages/                 ForbiddenPage, NotFoundPage
  core/                    app-wide infrastructure; no business features
    config/                env.ts: build-time configuration from .env.<mode> (apiBaseUrl, auth mode)
    http/                  createHttpClient (fetch), apiClient instance, ApiError, globalErrorMessage()
    auth/                  authStore (token), session.ts (GET /me via TanStack Query), RequireAuth, RequirePermission, SignInPage
    modules/               FeatureModule contract, RouteHandle, collectNavigation()
    navigation/            NavigationItem, visibleNavigation()
    notifications/         notification store + useNotifications()
    query/                 the shared QueryClient (cleared on sign-out)
    errors/                global error listeners, RouteErrorPage
  shared/                  business-agnostic building blocks
    components/            PageHeader, SectionTabs, StateMessage, ResultPanel, Dialog, StatusBadge
    lib/                   humanize, formatDate, buildQueryString, cx
    types/                 ProblemDetails, PagedResult
  modules/
    account-management/    implemented (see below)
    customer-management/ fund-transfer/ payment-management/ loan-management/   README placeholders only
  styles/global.css        design tokens and base styles
  test/                    Vitest setup and helpers (fake JWTs, fetch mock, render helpers)
```

### Anatomy of a module

```text
modules/<name>/
  index.ts        public surface: exports a FeatureModule (+ types/constants other code may need)
  routes.ts       child routes, mounted at FeatureModule.basePath; pages loaded with `lazy`
  api/            typed endpoint calls through apiClient, and query keys
  hooks/          TanStack Query hooks and module-local state hooks
  components/     presentational components used only by this module
  pages/          route-level components
  types/          API contract types and the module's permissions
```

### Buttons, states and menus

| Use | For |
|---|---|
| `.button` (primary) | The one thing most people do on the page |
| `.button--secondary` | A real alternative |
| `.button--tertiary` | Rarely needed, or something we would rather people did not do by accident |
| `.button--danger` | Cannot be undone; ask for confirmation in a `Dialog` |

- **Loading** is a skeleton, **error** has "Try again", **empty** says so: `StateMessage`.
- **Processing, success, waiting, failure** of a money movement: `ResultPanel`. A refusal says that no money moved. When
  the answer was lost, never offer a blind retry without an idempotency key.
- One menu entry per section. Pages that belong together are `SectionTabs` of it (`covers` keeps the entry highlighted);
  actions such as opening or closing an account are on the page they concern (`hiddenWith` on `NavigationItem` hides an entry from one group only).

### Dependency rules (enforced by ESLint, `npm run lint`)

```mermaid
flowchart LR
    app["app/"] --> modules["modules/*"]
    app --> core["core/"]
    app --> shared["shared/"]
    modules --> core
    modules --> shared
    core --> shared
```

- `app/` may import anything; nothing imports `app/`.
- A module is imported only through its `index.ts` (`@/modules/account-management`). Importing
  `@/modules/<name>/<anything>` is a lint error.
- Modules do not use each other's internals. Something two modules need moves to `core/` or `shared/`.
- `shared/` imports nothing from `core/`, `modules/` or `app/`.

## Start-up, authentication and navigation flow

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant R as Router
    participant RA as RequireAuth
    participant AS as authStore
    participant Q as TanStack Query (GET /me)
    participant HC as apiClient
    participant API as API /api/v1
    participant RP as RequirePermission

    U->>R: navigate /accounts
    R->>RA: render authenticated shell
    RA->>AS: token present and not expired?
    alt no token or expired
        RA-->>R: <Navigate> /sign-in?returnUrl=/accounts
        U->>AS: paste development token (development builds only)
        AS->>AS: decode, check shape and exp, store in sessionStorage
        R->>R: navigate to returnUrl (only same-site paths accepted)
    end
    RA->>Q: useCurrentUser() (cached for the session)
    Q->>HC: get('me')
    HC->>API: Authorization: Bearer token (only for apiBaseUrl)
    API-->>HC: 200 {subjectId, roles, permissions, scope}
    HC-->>Q: CurrentUser
    RA-->>R: render MainLayout
    R->>RP: /accounts (FeatureModule.permission = accounts.read)
    alt permission granted by server
        RP-->>R: <Outlet> → lazy-load the module's page
    else
        RP-->>R: <Navigate> /forbidden
    end
    Note over HC,API: Any later 401 → signOut → RequireAuth redirects to /sign-in. 403/429/5xx/unreachable → toast with correlation id.
```

Key points:

- **The UI never decides authorization by itself.** Permissions shown in the UI come from `GET /api/v1/me`, which
  the server computes. Route guards and hidden navigation only improve usability; the API enforces every permission
  and data-scope rule on every request.
- `RequireAuth` renders nothing of the shell until the session has loaded. If `/me` fails, it signs out and
  redirects to sign-in.
- `apiClient` attaches the token only to URLs under `apiBaseUrl`, so the token never leaks to third-party hosts.
- Every failure becomes a typed `ApiError` (status, title, detail, `code`, field errors, `correlationId`), so
  pages can show precise messages. Status 0 means the service was unreachable.
- Signing out clears the TanStack Query cache, so no data of the previous user stays in memory.
- The sign-in page accepts only `returnUrl` values that start with `/` and not `//` (open-redirect protection).

## Authentication modes

| Mode | Build | Status | Behaviour |
|---|---|---|---|
| `development-token` | `npm run dev` / `npm run build:dev` (`.env.development`) | **Implemented** | Developer pastes a JWT created with `dotnet user-jwts`; kept in `sessionStorage` (cleared when the tab closes) |
| `oidc` | `npm run build` (`.env.production`) | **Planned** | Authorization code + PKCE against the bank IdP, tokens in memory only. Not implemented: the production build refuses development tokens and therefore cannot sign in yet |

`VITE_AUTH_MODE` is read by `core/config/env.ts`; any value other than `development-token` falls back to `oidc`
(fail closed). Development tokens are validated by the API exactly like production tokens (signature, issuer,
audience, lifetime); there is no bypass. See [ADR-0005](adr/0005-identity-and-access-scope.md) and `docs/06-security/`.

## Module: Account Management

| Piece | File (under `src/modules/account-management/`) | Role |
|---|---|---|
| Public surface | `index.ts` | `accountManagementModule` (base path `accounts`, permission `accounts.read`, sidebar entry, routes), `AccountPermissions` |
| Routes | `routes.ts` | Index route, lazy-loads the dashboard page |
| API client | `api/accountsApi.ts` | Typed calls to `/api/v1/accounts`; only non-empty filters become query parameters; `accountKeys` query keys |
| Server state | `hooks/useAccounts.ts` | TanStack Query hook keyed by the filter (cancels superseded requests) |
| Page | `pages/AccountsDashboardPage` | Status summary, filter, table, paging, empty/error states with retry |
| Components | `components/AccountTable`, `components/StatusFilter` | Presentational; props only |

Implemented screens: accounts dashboard (list with status filter and paging). Not implemented: account details,
create-account form, approval/lifecycle actions. Status counts on the dashboard are computed for the current page
only.

## Adding a module

1. Create `src/modules/<name>/` with the anatomy above.
2. In `index.ts`, export a `FeatureModule`: `id`, `basePath`, `breadcrumb`, `permission`, `navigation` (sidebar
   entries with their permission) and `routes` (use `lazy` so pages are code-split; set `handle.title`).
3. Add it to `featureModules` in `src/app/modules.ts`.
4. Call the API only through `apiClient` from `@/core/http` with relative paths (`'customers'`); never hard-code
   hosts.
5. Add tests next to the code (`*.test.ts(x)`); `src/test/helpers.tsx` provides fake tokens, `mockFetch` and render
   helpers with a fresh query cache.

The shell (routes, permission guard, sidebar, breadcrumbs, document title) needs no change: it is built from the
registered modules and filtered by the server-reported permissions.

## Cross-cutting UI concerns

| Concern | Implementation |
|---|---|
| Errors | `apiClient` reports 403/429/5xx/unreachable as toasts (with correlation id); `RouteErrorPage` for render/lazy-load failures; global `error`/`unhandledrejection` listeners for anything else |
| Accessibility | Skip link, landmarks, `role="alert"` for errors, `aria-live` toasts, visible focus, responsive sidebar |
| Styling | Design tokens in `src/styles/global.css`; component styles in co-located `*.module.css` |
| Security headers | Set by the serving tier (`frontend/nginx/default.conf`). The Vite build emits no inline scripts, so a strict CSP (`script-src 'self'`) works |
| API proxy (dev) | `vite.config.ts`: `/api` and `/health` → `http://localhost:5080`; dev server on port 4200 (matches the API's Development CORS origin) |

## End-to-end testing readiness

No browser end-to-end suite exists yet. The intended tool is Playwright against the docker-compose stack, using
`dotnet user-jwts` tokens per role (admin, teller, customer) to cover sign-in, scoped account lists and
forbidden navigation. Components already expose stable roles and text for such tests.
