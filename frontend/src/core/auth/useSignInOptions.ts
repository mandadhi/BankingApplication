import { useQuery } from '@tanstack/react-query';
import { authApi, DEFAULT_PASSWORD_MIN_LENGTH, type SignInOptions } from './authApi';

const FALLBACK: SignInOptions = {
  passwordSignInEnabled: true,
  selfSignupEnabled: true,
  passwordMinLength: DEFAULT_PASSWORD_MIN_LENGTH,
  demoAccounts: [],
  demoPassword: null,
};

/** GET auth/options. While loading, or if it fails, the pages fall back to the contract defaults. */
export function useSignInOptions() {
  const query = useQuery({
    queryKey: ['auth', 'options'],
    queryFn: ({ signal }) => authApi.options(signal),
    staleTime: 60_000,
    retry: false,
  });
  // Older API versions omit passwordSignInEnabled: treat a missing value as enabled.
  const options = query.data ? { ...FALLBACK, ...query.data } : FALLBACK;
  return { ...query, options };
}
