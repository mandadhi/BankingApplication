# Banking Platform — Web (React)

React 19 + TypeScript single-page application for the Banking Platform API, built with Vite and organised as
**feature modules**.

| Command                            | Purpose                                                                                        |
| ---------------------------------- | ---------------------------------------------------------------------------------------------- |
| `npm run dev`                      | Dev server on http://localhost:4200; `/api` and `/health` are proxied to http://localhost:5080 |
| `npm run build`                    | Production build (`oidc` auth mode) into `dist/`                                               |
| `npm run build:dev`                | Development build (development-token sign-in)                                                  |
| `npm run test` / `npm run test:ci` | Vitest + Testing Library (watch / single run)                                                  |
| `npm run lint`                     | ESLint, including the module-boundary rules                                                    |
| `npm run typecheck`                | TypeScript project build, no output                                                            |
| `npm run format:check`             | Prettier check (CI gate)                                                                       |

Requires Node 24 LTS (or 22.22+). Install with `npm ci`.

## Stack

| Concern            | Choice                                                                                 |
| ------------------ | -------------------------------------------------------------------------------------- |
| Build / dev server | Vite                                                                                   |
| Routing            | React Router (data router, lazy routes)                                                |
| Server state       | TanStack Query (caching, cancellation, retry-on-demand)                                |
| Client state       | React state; small external stores (`useSyncExternalStore`) for auth and notifications |
| Styling            | Global design tokens (`src/styles/global.css`) + CSS Modules per component             |
| Tests              | Vitest, jsdom, Testing Library                                                         |

## Structure

```
src/
  main.tsx                 entry point: global styles, global error listeners, <App />
  app/                     composition root (nothing imports from here)
    App.tsx                providers + router
    modules.ts             ← the list of enabled feature modules
    providers/             app-wide React providers (TanStack Query)
    router/                route tree built from the modules, breadcrumbs and document title
    layouts/               RootLayout, MainLayout (sidebar, header, breadcrumbs), AuthLayout, Toasts
    pages/                 shell pages: Forbidden, NotFound
  core/                    app-wide infrastructure, no business features
    config/                build-time environment (.env.<mode>)
    http/                  fetch-based API client, ApiError, error → notification policy
    auth/                  token store, GET /me session, RequireAuth, RequirePermission, sign-in page
    modules/               FeatureModule contract
    navigation/            navigation items and permission filtering
    notifications/         toast store
    query/                 the shared QueryClient
    errors/                global error listeners, route error page
  shared/                  business-agnostic building blocks
    components/            PageHeader, StateMessage, StatusBadge
    lib/                   humanize, formatDate, queryString, classNames
    types/                 ProblemDetails, PagedResult
  modules/                 one folder per business feature (mirrors backend/src/Modules)
    account-management/
      index.ts             public surface: exports the FeatureModule
      routes.ts            lazy child routes
      api/                 typed endpoint calls + query keys
      hooks/               TanStack Query hooks
      components/          module-only presentational components
      pages/               route components
      types/               contract types, permissions
    */README.md            planned modules (no code)
  styles/global.css        design tokens and base styles
  test/                    test setup and helpers
```

### Dependency rules (enforced by `npm run lint`)

```
app ──► modules ──► core ──► shared
  └──────────────────┴────────┘
```

- `app/` may import anything; nothing imports `app/`.
- A module is imported **only** through its `index.ts` (`@/modules/account-management`), never its folders.
- Modules don't import each other's internals; shared needs go to `core/` or `shared/`.
- `shared/` imports nothing from `core/`, `modules/` or `app/`.

### Adding a module

1. Create `src/modules/<name>/` with the folders above and an `index.ts` exporting a `FeatureModule`:
   `id`, `basePath`, `breadcrumb`, `permission`, `navigation`, and lazy `routes`.
2. Add it to `src/app/modules.ts`.

Routes, the sidebar entry, the permission guard and breadcrumbs follow automatically.

**What the UI can and cannot decide**

- The UI hides navigation the user has no permission for. That is a convenience only.
- The API enforces every permission and data scope.
- Permissions shown in the UI come from `GET /api/v1/me`, not from decoding the token.
