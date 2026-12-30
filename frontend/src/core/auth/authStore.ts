import { env, type AuthMode } from '../config/env';
import { decodePayload, isExpired, msUntilExpiry, type JwtPayload } from './jwt';

const STORAGE_KEY = 'banking.session';

/** Response of POST auth/signin and auth/signup. */
export interface Session {
  readonly accessToken: string;
  readonly expiresAtUtc: string;
  readonly subjectId: string;
  readonly displayName: string;
  readonly role: string;
}

/**
 * Holds the caller's access token: one issued by the bank's sign-in (any build) or, in development builds, a
 * pasted developer token. The UI never makes authorization decisions from token contents: roles, permissions and
 * data scope come from GET /me, and the API re-authorizes every request.
 */
export interface AuthStore {
  readonly supportsDevelopmentTokens: boolean;
  getToken(): string | null;
  isAuthenticated(): boolean;
  /** Claims of the current token, for display and form prefill only. */
  getClaims(): JwtPayload | null;
  /** Stores a token issued by POST auth/signin or auth/signup. */
  signIn(session: Session): void;
  /** Development only: accept a token from `backend/scripts/dev-jwt.py`. The API decides whether it is valid. */
  signInWithDevelopmentToken(rawToken: string): void;
  signOut(): void;
  subscribe(listener: () => void): () => void;
}

// setTimeout takes a 32-bit delay; longer sessions re-arm the timer.
const MAX_TIMER_MS = 2_147_000_000;

export function createAuthStore(mode: AuthMode, storage: Storage = sessionStorage): AuthStore {
  const supportsDevelopmentTokens = mode === 'development-token';
  const listeners = new Set<() => void>();
  let expiryTimer: ReturnType<typeof setTimeout> | undefined;

  const restore = (): string | null => {
    const stored = storage.getItem(STORAGE_KEY);
    return stored && !isExpired(stored) ? stored : null;
  };
  let token: string | null = null;

  const set = (next: string | null): void => {
    clearTimeout(expiryTimer);
    if (next) {
      armExpiry(next);
    }
    if (next === token) {
      return;
    }
    token = next;
    listeners.forEach((listener) => listener());
  };

  // Ends the session when the token expires, so the UI never keeps showing data it can no longer refresh.
  function armExpiry(current: string): void {
    const remaining = msUntilExpiry(current);
    expiryTimer = setTimeout(
      () => {
        if (token !== current) {
          return;
        }
        if (isExpired(current)) {
          storage.removeItem(STORAGE_KEY);
          set(null);
        } else {
          armExpiry(current);
        }
      },
      Math.min(remaining, MAX_TIMER_MS),
    );
  }

  const accept = (candidate: string): void => {
    // sessionStorage: cleared when the tab closes.
    storage.setItem(STORAGE_KEY, candidate);
    set(candidate);
  };

  set(restore());

  return {
    supportsDevelopmentTokens,
    getToken: () => token,
    isAuthenticated: () => token !== null && !isExpired(token),
    getClaims: () => (token ? decodePayload(token) : null),
    signIn(session) {
      const candidate = session.accessToken;
      if (decodePayload(candidate) === null || isExpired(candidate)) {
        throw new Error('The bank returned an unusable session. Try signing in again.');
      }
      accept(candidate);
    },
    signInWithDevelopmentToken(rawToken) {
      if (!supportsDevelopmentTokens) {
        throw new Error('Development tokens are disabled in this build.');
      }
      const candidate = rawToken.trim().replace(/^Bearer\s+/i, '');
      if (decodePayload(candidate) === null) {
        throw new Error('The value is not a JSON Web Token.');
      }
      if (isExpired(candidate)) {
        throw new Error('The token has expired.');
      }
      accept(candidate);
    },
    signOut() {
      storage.removeItem(STORAGE_KEY);
      set(null);
    },
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}

export const authStore = createAuthStore(env.auth.mode);
