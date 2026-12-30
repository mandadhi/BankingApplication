import { useMemo, useSyncExternalStore } from 'react';
import { authStore } from './authStore';
import { decodePayload, isExpired, type JwtPayload } from './jwt';

/** Reactive view of {@link authStore}. */
export function useAuth() {
  const token = useSyncExternalStore(authStore.subscribe, authStore.getToken);
  return {
    token,
    isAuthenticated: token !== null && !isExpired(token),
    supportsDevelopmentTokens: authStore.supportsDevelopmentTokens,
    signInWithDevelopmentToken: authStore.signInWithDevelopmentToken,
    signOut: authStore.signOut,
  };
}

/** Name and email from the current token, for greetings and form prefill. Never used for authorization. */
export function useSessionClaims(): JwtPayload | null {
  const { token } = useAuth();
  return useMemo(() => (token ? decodePayload(token) : null), [token]);
}
