import { fakeJwt, validToken } from '@/test/helpers';
import { createAuthStore } from './authStore';
import { isExpired } from './jwt';

describe('authStore', () => {
  beforeEach(() => sessionStorage.clear());

  it('accepts a well-formed, unexpired development token', () => {
    const auth = createAuthStore('development-token');
    auth.signInWithDevelopmentToken(`Bearer ${validToken()}`);
    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.getToken()).not.toContain('Bearer');
  });

  it('rejects values that are not JWTs', () => {
    const auth = createAuthStore('development-token');
    expect(() => auth.signInWithDevelopmentToken('hello')).toThrow(/JSON Web Token/);
    expect(auth.isAuthenticated()).toBe(false);
  });

  it('rejects expired tokens', () => {
    const auth = createAuthStore('development-token');
    const expired = fakeJwt({ sub: 'x', exp: Math.floor(Date.now() / 1000) - 10 });
    expect(() => auth.signInWithDevelopmentToken(expired)).toThrow(/expired/);
  });

  it('refuses development tokens in OIDC builds', () => {
    const auth = createAuthStore('oidc');
    expect(() => auth.signInWithDevelopmentToken(validToken())).toThrow(/disabled/);
  });

  it('restores a stored token, and signOut clears it and the storage', () => {
    createAuthStore('development-token').signInWithDevelopmentToken(validToken());
    const auth = createAuthStore('development-token');
    expect(auth.isAuthenticated()).toBe(true);

    const listener = vi.fn();
    auth.subscribe(listener);
    auth.signOut();
    expect(auth.isAuthenticated()).toBe(false);
    expect(sessionStorage.length).toBe(0);
    expect(listener).toHaveBeenCalledOnce();
  });

  it('treats tokens without exp as expired', () => {
    expect(isExpired(fakeJwt({ sub: 'x' }))).toBe(true);
  });
});

describe('authStore with bank-issued sessions', () => {
  beforeEach(() => sessionStorage.clear());
  afterEach(() => vi.useRealTimers());

  const session = (exp: number) => ({
    accessToken: fakeJwt({ sub: 'cust-1', exp, name: 'Noah Garcia', given_name: 'Noah' }),
    expiresAtUtc: new Date(exp * 1000).toISOString(),
    subjectId: 'cust-1',
    displayName: 'Noah Garcia',
    role: 'Customer',
  });

  it('accepts a bank session in any build and restores it', () => {
    createAuthStore('oidc').signIn(session(Math.floor(Date.now() / 1000) + 3600));
    const restored = createAuthStore('oidc');
    expect(restored.isAuthenticated()).toBe(true);
    expect(restored.getClaims()?.given_name).toBe('Noah');
  });

  it('rejects an already-expired session', () => {
    const auth = createAuthStore('oidc');
    expect(() => auth.signIn(session(Math.floor(Date.now() / 1000) - 5))).toThrow(/unusable/);
    expect(auth.isAuthenticated()).toBe(false);
  });

  it('signs out by itself when the token expires', () => {
    vi.useFakeTimers();
    const auth = createAuthStore('oidc');
    auth.signIn(session(Math.floor(Date.now() / 1000) + 60));
    const listener = vi.fn();
    auth.subscribe(listener);
    vi.advanceTimersByTime(61_000);
    expect(auth.getToken()).toBeNull();
    expect(sessionStorage.length).toBe(0);
    expect(listener).toHaveBeenCalledOnce();
  });
});
