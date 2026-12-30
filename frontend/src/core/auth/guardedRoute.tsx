import type { RouteObject } from 'react-router';
import { RequirePermission } from './RequirePermission';

/**
 * Wraps child routes in a pathless route that requires `permission`. Lets one feature module serve different
 * roles: each group of pages declares its own permission. UX only; the API enforces the same permissions.
 */
export function guardedRoute(permission: string, children: RouteObject[]): RouteObject {
  return { element: <RequirePermission permission={permission} />, children };
}
