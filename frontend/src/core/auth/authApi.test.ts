import { ApiError } from '../http/ApiError';
import { passwordChecks, signInErrorMessage, signUpErrors } from './authApi';

const apiError = (status: number, code: string | null, detail: string | null = null, fields = {}) =>
  new ApiError(status, 'x', detail, code, fields, null);

describe('signInErrorMessage', () => {
  it('reads the same for an unknown email and a wrong password', () => {
    expect(signInErrorMessage(apiError(401, 'auth.invalid_credentials'))).toMatch(
      /email or password is not right/,
    );
    expect(signInErrorMessage(apiError(401, null))).toMatch(/email or password is not right/);
  });

  it('shows the API detail for a locked sign-in', () => {
    expect(signInErrorMessage(apiError(423, 'auth.locked_out', 'Try again after 10:45.'))).toBe(
      'Try again after 10:45.',
    );
  });

  it('explains disabled sign-ins, rate limits and outages', () => {
    expect(signInErrorMessage(apiError(403, 'auth.disabled'))).toMatch(/switched off/);
    expect(signInErrorMessage(apiError(429, 'rate_limited'))).toMatch(/Wait a minute/);
    expect(signInErrorMessage(apiError(0, null))).toMatch(/could not reach/);
  });
});

describe('signUpErrors', () => {
  it('maps a taken email to the email field', () => {
    expect(signUpErrors(apiError(409, 'auth.email_taken')).fields.email).toMatch(
      /already has an account/,
    );
  });

  it('maps validation errors to camelCase fields', () => {
    const mapped = signUpErrors(
      apiError(400, 'validation_failed', null, { Password: ['Too short.'] }),
    );
    expect(mapped.fields).toEqual({ password: 'Too short.' });
    expect(mapped.form).toBeNull();
  });

  it('explains closed sign-up', () => {
    expect(signUpErrors(apiError(403, 'auth.signup_closed')).form).toMatch(/closed/);
  });
});

describe('passwordChecks', () => {
  it('follows the contract rule', () => {
    const met = (p: string) => passwordChecks(p, 'noah@example.com', 10).map((c) => c.met);
    expect(met('short1')).toEqual([false, true, true]);
    expect(met('onlyletterspassword')).toEqual([true, false, true]);
    expect(met('noah-garcia-2026')).toEqual([true, true, false]);
    expect(met('river-stone-42')).toEqual([true, true, true]);
  });
});
