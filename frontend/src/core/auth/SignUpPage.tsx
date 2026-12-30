import { useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { BANK_NAME } from '../config/brand';
import { authApi, passwordChecks, signUpErrors } from './authApi';
import { authStore } from './authStore';
import { PasswordInput } from './PasswordInput';
import { safeReturnUrl } from './returnUrl';
import { currentUserQuery } from './session';
import styles from './AuthForms.module.css';
import { useSignInOptions } from './useSignInOptions';

/** Where a new customer goes after signing up: the open-account wizard, which starts with their details. */
export const ONBOARDING_PATH = '/accounts/open';

type Field = 'firstName' | 'lastName' | 'email' | 'password' | 'confirm' | 'consent';

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** Customer self sign-up. Creates the sign-in only; personal details and the account come next. */
export function SignUpPage() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const { options, isPending } = useSignInOptions();
  const [values, setValues] = useState({
    firstName: '',
    lastName: '',
    email: '',
    password: '',
    confirm: '',
  });
  const [consent, setConsent] = useState(false);
  const [errors, setErrors] = useState<Partial<Record<Field, string>>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const checks = passwordChecks(values.password, values.email, options.passwordMinLength);
  const returnUrl = searchParams.get('returnUrl');
  const set = (field: keyof typeof values) => (value: string) => {
    setValues((v) => ({ ...v, [field]: value }));
    setErrors((e) => ({ ...e, [field]: undefined }));
  };

  function validate(): Partial<Record<Field, string>> {
    const found: Partial<Record<Field, string>> = {};
    if (!values.firstName.trim()) found.firstName = 'Enter your first name.';
    if (!values.lastName.trim()) found.lastName = 'Enter your last name.';
    if (!EMAIL.test(values.email.trim()))
      found.email = 'Enter an email address like name@example.com.';
    if (!checks.every((c) => c.met))
      found.password = 'Choose a password that meets every rule below.';
    if (values.confirm !== values.password || !values.confirm)
      found.confirm = 'The two passwords do not match.';
    if (!consent) found.consent = 'Confirm that the details are yours to continue.';
    return found;
  }

  async function submit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setFormError(null);
    const found = validate();
    setErrors(found);
    const first = Object.keys(found)[0];
    if (first) {
      document.getElementById(`signup-${first}`)?.focus();
      return;
    }
    setBusy(true);
    try {
      const session = await authApi.signUp({
        firstName: values.firstName.trim(),
        lastName: values.lastName.trim(),
        email: values.email.trim(),
        password: values.password,
      });
      queryClient.removeQueries({ queryKey: currentUserQuery.queryKey });
      authStore.signIn(session);
      await queryClient.fetchQuery(currentUserQuery);
      await navigate(returnUrl ? safeReturnUrl(returnUrl) : ONBOARDING_PATH, { replace: true });
    } catch (e) {
      const mapped = signUpErrors(e);
      setFormError(mapped.form);
      setErrors(mapped.fields as Partial<Record<Field, string>>);
    } finally {
      setBusy(false);
    }
  }

  if (!isPending && !options.selfSignupEnabled) {
    return (
      <>
        <h1 className={styles.title}>Open an account</h1>
        <p className={styles.lead}>
          Online sign-up is closed at the moment. Visit a branch to open an account, or sign in if
          you already bank with us.
        </p>
        <Link className={styles.submit} to="/sign-in">
          Sign in
        </Link>
      </>
    );
  }

  const describe = (field: Field, extra?: string) =>
    [errors[field] ? `signup-${field}-error` : null, extra].filter(Boolean).join(' ') || undefined;

  return (
    <>
      <h1 className={styles.title}>Open an account</h1>
      <p className={styles.lead}>
        First, create your sign-in. Next you add your personal details and choose an account; a
        member of staff then reviews your application.
      </p>

      <form className={styles.form} onSubmit={(e) => void submit(e)} noValidate>
        <div className={styles.pair}>
          <TextField
            id="firstName"
            label="First name"
            autoComplete="given-name"
            value={values.firstName}
            onChange={set('firstName')}
            error={errors.firstName}
          />
          <TextField
            id="lastName"
            label="Last name"
            autoComplete="family-name"
            value={values.lastName}
            onChange={set('lastName')}
            error={errors.lastName}
          />
        </div>
        <TextField
          id="email"
          label="Email"
          type="email"
          autoComplete="email"
          value={values.email}
          onChange={set('email')}
          error={errors.email}
        />

        <div className={styles.field}>
          <label htmlFor="signup-password">Password</label>
          <PasswordInput
            id="signup-password"
            autoComplete="new-password"
            value={values.password}
            onChange={set('password')}
            invalid={Boolean(errors.password)}
            describedBy={describe('password', 'signup-password-rules')}
          />
          <ul id="signup-password-rules" className={styles.rules} aria-label="Password rules">
            {checks.map((check) => (
              <li key={check.label} data-met={check.met}>
                <span aria-hidden="true">{check.met ? '✓' : '·'}</span> {check.label}
                <span className="visually-hidden">{check.met ? ' (done)' : ' (not yet)'}</span>
              </li>
            ))}
          </ul>
          <FieldError field="password" message={errors.password} />
        </div>

        <div className={styles.field}>
          <label htmlFor="signup-confirm">Repeat password</label>
          <PasswordInput
            id="signup-confirm"
            autoComplete="new-password"
            value={values.confirm}
            onChange={set('confirm')}
            invalid={Boolean(errors.confirm)}
            describedBy={describe('confirm')}
          />
          <FieldError field="confirm" message={errors.confirm} />
        </div>

        <div className={styles.consent}>
          <input
            id="signup-consent"
            type="checkbox"
            checked={consent}
            onChange={(e) => {
              setConsent(e.target.checked);
              setErrors((x) => ({ ...x, consent: undefined }));
            }}
            aria-invalid={errors.consent ? true : undefined}
            aria-describedby={describe('consent')}
          />
          <label htmlFor="signup-consent">
            These details are mine, and I agree that {BANK_NAME} may check them before opening an
            account.
          </label>
        </div>
        <FieldError field="consent" message={errors.consent} />

        {formError && (
          <p className={styles.error} role="alert">
            {formError}
          </p>
        )}
        <button type="submit" className={styles.submit} disabled={busy}>
          {busy ? 'Creating your sign-in…' : 'Create sign-in'}
        </button>
      </form>

      <p className={styles.switch}>
        Already with us? <Link to="/sign-in">Sign in</Link>
      </p>
    </>
  );
}

function TextField(props: {
  readonly id: Field;
  readonly label: string;
  readonly value: string;
  readonly onChange: (value: string) => void;
  readonly error?: string;
  readonly type?: string;
  readonly autoComplete: string;
}) {
  return (
    <div className={styles.field}>
      <label htmlFor={`signup-${props.id}`}>{props.label}</label>
      <input
        id={`signup-${props.id}`}
        type={props.type ?? 'text'}
        autoComplete={props.autoComplete}
        value={props.value}
        onChange={(e) => props.onChange(e.target.value)}
        aria-invalid={props.error ? true : undefined}
        aria-describedby={props.error ? `signup-${props.id}-error` : undefined}
      />
      <FieldError field={props.id} message={props.error} />
    </div>
  );
}

function FieldError({ field, message }: { readonly field: Field; readonly message?: string }) {
  return message ? (
    <p id={`signup-${field}-error`} className={styles.fieldError}>
      {message}
    </p>
  ) : null;
}
