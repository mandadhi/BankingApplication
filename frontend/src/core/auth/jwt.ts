export interface JwtPayload {
  readonly exp?: number;
  readonly sub?: string;
  readonly name?: string;
  readonly given_name?: string;
  readonly family_name?: string;
  readonly email?: string;
  readonly unique_name?: string;
}

/** Reads a JWT payload without verifying it. Only the API verifies tokens; the UI never trusts the contents. */
export function decodePayload(token: string): JwtPayload | null {
  const parts = token.split('.');
  if (parts.length !== 3) {
    return null;
  }
  try {
    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
    const binary = atob(base64);
    // Decode UTF-8 so names with accents survive.
    const json = new TextDecoder().decode(Uint8Array.from(binary, (c) => c.charCodeAt(0)));
    const payload: unknown = JSON.parse(json);
    return typeof payload === 'object' && payload !== null ? (payload as JwtPayload) : null;
  } catch {
    return null;
  }
}

/** Tokens without `exp` count as expired. */
export function isExpired(token: string, now: number = Date.now()): boolean {
  const exp = decodePayload(token)?.exp;
  return exp === undefined || exp * 1000 <= now;
}

/** Milliseconds until the token expires (0 when already expired or without `exp`). */
export function msUntilExpiry(token: string, now: number = Date.now()): number {
  const exp = decodePayload(token)?.exp;
  return exp === undefined ? 0 : Math.max(0, exp * 1000 - now);
}
