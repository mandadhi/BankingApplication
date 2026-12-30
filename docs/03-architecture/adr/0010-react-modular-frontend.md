# ADR-0010: React with a modular (feature-module) architecture for the frontend

- Status: Accepted
- Date: 2026-12-18

## Context

The initial UI was an Angular 22 application in `frontend/banking-platform-ui`, next to the .NET solution at the
repository root. The team chose to standardise the UI on React, and to make the repository easier to navigate by
separating the two applications. The UI was small when the decision was made: a shell, development-token sign-in and
a read-only accounts dashboard. Porting it was therefore cheap.

The backend is a modular monolith (ADR-0001) with one folder per business module. The frontend should mirror that,
so a feature can be found in both halves by the same name, and so each module stays independently understandable.

## Decision

- Repository layout: `backend/` holds the whole .NET solution (solution, build props, `src/`, `tests/`,
  `database/`); `frontend/` holds the React application. Each has its own `.editorconfig`, `.dockerignore`,
  Dockerfile and README. The backend architecture (class-library modules, MediatR CQRS) is unchanged.
- Frontend stack: React 19 + TypeScript (strict), Vite, React Router (data router, lazy routes), TanStack Query for
  server state, CSS Modules, Vitest + Testing Library, ESLint + Prettier.
- Modular architecture: `src/app` (composition root), `src/core` (auth, HTTP, config, navigation, notifications,
  errors), `src/shared` (business-agnostic), `src/modules/<name>` (one folder per business module). Each module
  exports a `FeatureModule` description (routes, navigation, permission) from its `index.ts`; the app registers
  modules in `src/app/modules.ts`.
- Boundaries are lint rules: modules are imported only through their index; `shared/` imports nothing from `core/`,
  `modules/` or `app/`; nothing imports `app/`.
- Behaviour is preserved from the Angular app. That covers: token only sent to the API base URL; `ApiError` from problem
  details; 401 ends the session; toasts for 403/429/5xx with correlation id; permissions only from `GET /me`;
  open-redirect-safe return URL; development tokens refused in production builds; strict CSP compatible build.

## Alternatives considered

| Option | Why rejected |
|---|---|
| Keep Angular | Not the chosen team standard. |
| Next.js / Remix (framework mode) | Server rendering is not needed for an authenticated back-office SPA served by nginx; adds a Node runtime to deploy. |
| Redux Toolkit for all state | Most state is server state, which TanStack Query handles (caching, cancellation, refetch). The remaining client state is small. |
| Layer-first folders (`components/`, `hooks/`, `services/` at the top) | Spreads one feature across the tree; does not mirror backend modules. |

## Consequences

- Angular-specific documentation was updated; test file names changed from `*.spec.ts` to `*.test.ts(x)`.
- Commands now run from `backend/` or `frontend/`. CI jobs, Dependabot and docker-compose use those folders as their
  working directory or build context.
- The dev server keeps port 4200, so the API's Development CORS origin is unchanged.

## Follow-ups and revisit triggers

- OIDC (authorization code + PKCE) sign-in is still to be implemented (unchanged from before).
- Add Playwright end-to-end tests once more screens exist.
