import { lazy, Suspense, type ReactNode } from 'react';
import { useLocation } from 'react-router';
import { RequireAuth, useAuth } from '@/core/auth';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';

const LandingPage = lazy(async () => ({
  default: (await import('../pages/LandingPage/LandingPage')).LandingPage,
}));

/**
 * `/` is the public landing page for signed-out visitors and the role home for signed-in users. Any other path
 * under the shell requires a session (RequireAuth sends visitors to sign-in with a return URL).
 */
export function AppEntry({ shell }: { readonly shell: ReactNode }) {
  const { isAuthenticated } = useAuth();
  const { pathname } = useLocation();

  if (!isAuthenticated && (pathname === '/' || pathname === '/index.html')) {
    return (
      <Suspense fallback={<StateMessage state="loading" message="Loading…" />}>
        <LandingPage />
      </Suspense>
    );
  }
  return <RequireAuth>{shell}</RequireAuth>;
}
