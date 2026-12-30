import { Navigate, Outlet } from 'react-router';
import { usePermissions } from './session';

/**
 * Hides a feature from users without its permission. This improves UX only; the API enforces the same
 * permission on every request. Renders the child routes when allowed.
 */
export function RequirePermission({ permission }: { readonly permission?: string }) {
  const permissions = usePermissions();
  if (permission && !permissions.has(permission)) {
    return <Navigate to="/forbidden" replace />;
  }
  return <Outlet />;
}
