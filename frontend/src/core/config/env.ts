/**
 * - `development-token`: a developer pastes a token from `dotnet user-jwts` (development builds only).
 * - `oidc`: authorization code + PKCE against the bank's identity provider (not yet integrated).
 */
export type AuthMode = 'development-token' | 'oidc';

export interface AppEnvironment {
  /** Base URL of the versioned API. Relative, so the same build works behind any host. */
  readonly apiBaseUrl: string;
  readonly auth: { readonly mode: AuthMode };
}

/** Anything other than an explicit `development-token` falls back to `oidc` (fail closed). */
export function parseAuthMode(value: string | undefined): AuthMode {
  return value === 'development-token' ? 'development-token' : 'oidc';
}

/** Build-time configuration from `.env.<mode>`. Import this instead of reading `import.meta.env` in features. */
export const env: AppEnvironment = {
  apiBaseUrl: (import.meta.env.VITE_API_BASE_URL || '/api/v1').replace(/\/$/, ''),
  auth: { mode: parseAuthMode(import.meta.env.VITE_AUTH_MODE) },
};
