import { useEffect, type ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { authStore } from './authStore';
import { useCurrentUser } from './session';
import { useAuth } from './useAuth';

/** Requires a token and a successfully loaded server session; otherwise redirects to sign-in. */
export function RequireAuth({ children }: { readonly children: ReactNode }) {
  const { isAuthenticated } = useAuth();
  const user = useCurrentUser();
  const location = useLocation();

  useEffect(() => {
    if (user.isError) {
      authStore.signOut();
    }
  }, [user.isError]);

  if (!isAuthenticated || user.isError) {
    const returnUrl = location.pathname + location.search + location.hash;
    return <Navigate to={`/sign-in?returnUrl=${encodeURIComponent(returnUrl)}`} replace />;
  }
  if (user.isPending) {
    return <StateMessage state="loading" message="Loading your session…" />;
  }
  return children;
}
