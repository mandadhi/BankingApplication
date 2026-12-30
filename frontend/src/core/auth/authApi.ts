import { ApiError } from '../http/ApiError';
import { apiClient } from '../http/apiClient';
import type { Session } from './authStore';

/** GET auth/options: what the sign-in and sign-up pages may offer. */
export interface SignInOptions {
  /** False when the bank's own email and password sign-in is switched off (developer tokens only). */
  readonly passwordSignInEnabled: boolean;
  readonly selfSignupEnabled: boolean;
  readonly passwordMinLength: number;
  /** Development only; empty elsewhere. */
  readonly demoAccounts: readonly DemoAccount[];
  readonly demoPassword: string | null;
}

export interface DemoAccount {
  readonly email: string;
  readonly displayName: string;
  readonly role: string;
  readonly branchCode: string | null;
}

export interface SignUpRequest {
  readonly firstName: string;
  readonly lastName: string;
  readonly email: string;
  readonly password: string;
}

/** Anonymous endpoints of the bank's own sign-in (docs/05-api/role-workflows-api.md). */
export const authApi = {
  options: (signal?: AbortSignal) => apiClient.get<SignInOptions>('auth/options', { signal }),
  signIn: (email: string, password: string) =>
    apiClient.post<Session>('auth/signin', { body: { email, password } }),
  signUp: (request: SignUpRequest) => apiClient.post<Session>('auth/signup', { body: request }),
};

export const DEFAULT_PASSWORD_MIN_LENGTH = 10;

/** The message to show when sign-in fails. Unknown email and wrong password deliberately read the same. */
export function signInErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'auth.invalid_credentials':
        return 'The email or password is not right. Check both and try again.';
      case 'auth.locked_out':
        return error.detail ?? 'Too many attempts. Wait a few minutes, then try again.';
      case 'auth.disabled':
        return 'This sign-in has been switched off. Contact the bank to restore access.';
    }
    if (error.status === 429) {
      return 'Too many attempts. Wait a minute, then try again.';
    }
    if (error.status === 0) {
      return 'We could not reach the bank. Check your connection and try again.';
    }
    if (error.status === 401) {
      return 'The email or password is not right. Check both and try again.';
    }
    if (error.status >= 500) {
      return 'Sign-in is not working right now. Try again in a few minutes.';
    }
    return error.detail ?? 'You could not be signed in. Try again.';
  }
  return 'You could not be signed in. Try again.';
}

/** Field errors and a form-level message for a failed sign-up. */
export function signUpErrors(error: unknown): {
  readonly form: string | null;
  readonly fields: Readonly<Record<string, string>>;
} {
  if (error instanceof ApiError) {
    if (error.code === 'auth.signup_closed') {
      return {
        form: 'Online sign-up is closed at the moment. Visit a branch to open an account.',
        fields: {},
      };
    }
    if (error.code === 'auth.email_taken') {
      return {
        form: null,
        fields: { email: 'This email already has an account. Sign in instead.' },
      };
    }
    const fields: Record<string, string> = {};
    for (const [key, messages] of Object.entries(error.fieldErrors)) {
      if (messages[0]) {
        fields[key.charAt(0).toLowerCase() + key.slice(1)] = messages[0];
      }
    }
    if (Object.keys(fields).length > 0) {
      return { form: null, fields };
    }
    if (error.status === 0) {
      return { form: 'We could not reach the bank. Check your connection and try again.', fields };
    }
    return { form: error.detail ?? 'Your account could not be created. Try again.', fields };
  }
  return { form: 'Your account could not be created. Try again.', fields: {} };
}

export interface PasswordCheck {
  readonly label: string;
  readonly met: boolean;
}

/** The contract's password rule, as checks the form can show while the person types. */
export function passwordChecks(
  password: string,
  email: string,
  minLength: number,
): PasswordCheck[] {
  const local = email.split('@')[0]?.trim().toLowerCase() ?? '';
  return [
    { label: `At least ${minLength} characters`, met: password.length >= minLength },
    { label: 'A letter and a number', met: /[A-Za-z]/.test(password) && /\d/.test(password) },
    {
      label: 'Does not contain your email name',
      met: password.length > 0 && (local.length < 3 || !password.toLowerCase().includes(local)),
    },
  ];
}
