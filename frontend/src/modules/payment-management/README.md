# Payment Management module (not implemented)

Reserved module folder. When the backend Payment Management module exists, build it like
`modules/account-management`:

```
payment-management/
  index.ts        public surface: exports a FeatureModule (id, basePath "payments", navigation, routes, permission)
  routes.ts       lazy child routes
  api/            typed API calls and query keys
  hooks/          TanStack Query hooks (server state) and module-local state
  components/     presentational components used only by this module
  pages/          route-level components
  types/          API contract types and permissions
```

Then add the module to `src/app/modules.ts`. Nothing else in the app changes.
See docs/03-architecture/frontend-architecture.md#adding-a-module.
