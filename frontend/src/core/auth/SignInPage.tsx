import { useQueryClient } from '@tanstack/react-query';
import { useId, useMemo, useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { BANK_NAME } from '../config/brand';
import { authApi, signInErrorMessage, type DemoAccount } from './authApi';
import { authStore } from './authStore';
import { PasswordInput } from './PasswordInput';
import { safeReturnUrl } from './returnUrl';
import { roleName } from './roleLabel';
import { currentUserQuery } from './session';
import styles from './AuthForms.module.css';
import { useSignInOptions } from './useSignInOptions';

/** Email and password sign-in with the bank. Development builds also accept a pasted developer token. */
export function SignInPage() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const { options } = useSignInOptions();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const errorId = useId();
  const returnUrl = safeReturnUrl(searchParams.get('returnUrl'));
  const signUpHref =
    returnUrl === '/' ? '/sign-up' : `/sign-up?returnUrl=${encodeURIComponent(returnUrl)}`;

  async function finish(): Promise<void> {
    await queryClient.fetchQuery(currentUserQuery);
    await navigate(returnUrl, { replace: true });
  }

  async function submit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    if (!email.trim() || !password) {
      setError('Enter your email and password.');
      return;
    }
    setError(null);
    setBusy(true);
    try {
      const session = await authApi.signIn(email.trim(), password);
      queryClient.removeQueries({ queryKey: currentUserQuery.queryKey });
      authStore.signIn(session);
      await finish();
    } catch (e) {
      authStore.signOut();
      setError(signInErrorMessage(e));
    } finally {
      setBusy(false);
    }
  }

  function pickDemo(account: DemoAccount) {
    setEmail(account.email);
    setPassword(options.demoPassword ?? '');
    setError(null);
  }

  return (
    <>
      <h1 className={styles.title}>Sign in</h1>
      {!options.passwordSignInEnabled ? (
        <p className={styles.lead}>
          {authStore.supportsDevelopmentTokens
            ? 'Email and password sign-in is switched off on this server. Use a developer token below.'
            : 'Sign-in is not available at the moment. Try again later.'}
        </p>
      ) : (
        <>
          <p className={styles.lead}>Use the email and password of your {BANK_NAME} account.</p>

          <form className={styles.form} onSubmit={(e) => void submit(e)} noValidate>
            <div className={styles.field}>
              <label htmlFor="signin-email">Email</label>
              <input
                id="signin-email"
                type="email"
                autoComplete="username"
                inputMode="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                aria-invalid={error ? true : undefined}
                aria-describedby={error ? errorId : undefined}
              />
            </div>
            <div className={styles.field}>
              <label htmlFor="signin-password">Password</label>
              <PasswordInput
                id="signin-password"
                autoComplete="current-password"
                value={password}
                onChange={setPassword}
                invalid={Boolean(error)}
                describedBy={error ? errorId : undefined}
              />
            </div>
            {error && (
              <p id={errorId} className={styles.error} role="alert">
                {error}
              </p>
            )}
            <button type="submit" className={styles.submit} disabled={busy}>
              {busy ? 'Signing in…' : 'Sign in'}
            </button>
          </form>

          {options.selfSignupEnabled && (
            <p className={styles.switch}>
              New to {BANK_NAME}? <Link to={signUpHref}>Open an account</Link>
            </p>
          )}

          {options.demoAccounts.length > 0 && (
            <DemoAccounts
              accounts={options.demoAccounts}
              password={options.demoPassword}
              onPick={pickDemo}
            />
          )}
        </>
      )}

      {authStore.supportsDevelopmentTokens && (
        <DeveloperToken onSignedIn={finish} open={!options.passwordSignInEnabled} />
      )}
    </>
  );
}

function DemoAccounts({
  accounts,
  password,
  onPick,
}: {
  readonly accounts: readonly DemoAccount[];
  readonly password: string | null;
  readonly onPick: (account: DemoAccount) => void;
}) {
  const groups = useMemo(() => {
    const byRole = new Map<string, DemoAccount[]>();
    for (const account of accounts) {
      byRole.set(account.role, [...(byRole.get(account.role) ?? []), account]);
    }
    return [...byRole.entries()];
  }, [accounts]);

  return (
    <details className={styles.disclosure}>
      <summary>Demo accounts</summary>
      <p className={styles.note}>
        Development only. Pick a person to fill in the form
        {password ? ` (password ${password})` : ''}.
      </p>
      <div className={styles.demoGroups}>
        {groups.map(([role, members]) => (
          <div key={role} className={styles.demoGroup}>
            <h2 className={styles.demoRole}>{roleName(role)}</h2>
            <ul className={styles.demoList}>
              {members.map((account) => (
                <li key={account.email}>
                  <button
                    type="button"
                    className={styles.demoButton}
                    onClick={() => onPick(account)}
                  >
                    <span>{account.displayName}</span>
                    <span className={styles.demoMeta}>
                      {account.branchCode ? `${account.branchCode} · ` : ''}
                      {account.email}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          </div>
        ))}
      </div>
    </details>
  );
}

function DeveloperToken({
  onSignedIn,
  open,
}: {
  readonly onSignedIn: () => Promise<void>;
  readonly open: boolean;
}) {
  const [token, setToken] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>): Promise<void> {
    event.preventDefault();
    setError(null);
    setBusy(true);
    try {
      authStore.signInWithDevelopmentToken(token);
      await onSignedIn();
    } catch (e) {
      authStore.signOut();
      setError(e instanceof Error && e.message ? e.message : 'The API rejected this token.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <details className={styles.disclosure} open={open || undefined}>
      <summary>Use a developer token</summary>
      <form className={styles.form} onSubmit={(e) => void submit(e)} noValidate>
        <p className={styles.note}>
          Paste a token from <code>python3 backend/scripts/dev-jwt.py token dev-teller Teller</code>
          .
        </p>
        <label htmlFor="dev-token">Access token</label>
        <textarea
          id="dev-token"
          className={styles.token}
          rows={4}
          value={token}
          onChange={(e) => setToken(e.target.value)}
          autoComplete="off"
          spellCheck={false}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? 'dev-token-error' : undefined}
        />
        {error && (
          <p id="dev-token-error" className={styles.error} role="alert">
            {error}
          </p>
        )}
        <button type="submit" className="button button--secondary" disabled={!token.trim() || busy}>
          {busy ? 'Checking…' : 'Sign in with token'}
        </button>
      </form>
    </details>
  );
}
