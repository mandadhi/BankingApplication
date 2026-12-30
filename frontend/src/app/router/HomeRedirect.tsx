import { useMemo } from 'react';
import { Navigate } from 'react-router';
import { usePermissions } from '@/core/auth';
import { visibleNavigation, type NavigationItem } from '@/core/navigation';

/** Sends each user to their role's home: the first navigation entry (by order) they are allowed to see. */
export function HomeRedirect({ navigation }: { readonly navigation: readonly NavigationItem[] }) {
  const permissions = usePermissions();
  const target = useMemo(
    () => visibleNavigation(navigation, permissions)[0]?.path ?? '/forbidden',
    [navigation, permissions],
  );
  return <Navigate to={target} replace />;
}
