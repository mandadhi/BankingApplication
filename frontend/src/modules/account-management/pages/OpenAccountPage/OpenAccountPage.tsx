import { useState } from 'react';
import { Link } from 'react-router';
import { ApiError, errorDetail } from '@/core/http';
import { ProfileForm, useMyProfile } from '@/modules/customer-management';
import { useBranches } from '@/modules/operations';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { Stepper } from '../../components/Stepper/Stepper';
import { useAccountTypes, useApplyForAccount } from '../../hooks/useAccounts';
import {
  ACCOUNT_TYPE_NAMES,
  SUPPORTED_CURRENCIES,
  type AccountApplication,
  type CreateAccountResult,
} from '../../types/account';
import styles from './OpenAccountPage.module.css';

const STEPS = ['Your details', 'Choose your account', 'Review and submit'];

/**
 * Customer: apply for a new account. Step 1 confirms the personal details the bank needs, step 2 chooses the
 * product, step 3 submits. The application then waits for a bank employee's approval.
 */
export function OpenAccountPage() {
  const profile = useMyProfile();
  const types = useAccountTypes();
  const branches = useBranches();
  const apply = useApplyForAccount();
  const [step, setStep] = useState(0);
  const [editingProfile, setEditingProfile] = useState(false);
  const [application, setApplication] = useState<AccountApplication>({
    accountTypeCode: '',
    currency: 'USD',
    branchCode: '',
  });
  const [result, setResult] = useState<CreateAccountResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [closed, setClosed] = useState(false);

  const typeCode = application.accountTypeCode || types.data?.[0]?.code || '';
  const branchCode = application.branchCode || branches.data?.[0]?.code || '';
  const typeName =
    types.data?.find((t) => t.code === typeCode)?.name ?? ACCOUNT_TYPE_NAMES[typeCode] ?? typeCode;
  const branch = branches.data?.find((b) => b.code === branchCode);

  async function submit() {
    setError(null);
    try {
      setResult(await apply.mutateAsync({ ...application, accountTypeCode: typeCode, branchCode }));
    } catch (e) {
      if (e instanceof ApiError && e.code === 'account.applications_closed') {
        setClosed(true);
        setError(
          'We are not taking new account applications online at the moment. Your details are saved; try again later or visit a branch.',
        );
        return;
      }
      setError(errorDetail(e, 'Your application could not be submitted.'));
    }
  }

  if (result) {
    return (
      <>
        <PageHeader heading="Application submitted" />
        <section className={`card ${styles.done}`}>
          <span className={styles.check} aria-hidden="true">
            ✓
          </span>
          <h2>Thanks, we&apos;ve got your application</h2>
          <p className="muted">
            Your new {typeName} ({result.maskedAccountNumber}) is being reviewed by our team. You
            will get a notification when it is decided, and can use the account as soon as it&apos;s
            approved.
          </p>
          <div className="row" style={{ justifyContent: 'center' }}>
            <Link className="button" to="/accounts/my-applications">
              Track my application
            </Link>
            <Link className="button button--secondary" to="/money/overview">
              Back to overview
            </Link>
          </div>
        </section>
      </>
    );
  }

  if (profile.isPending) {
    return <StateMessage state="loading" message="Loading…" />;
  }
  if (profile.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(profile.error, 'Your details could not be loaded.')}
        onRetry={() => void profile.refetch()}
      />
    );
  }

  return (
    <>
      <PageHeader heading="Open an account" description="It takes about two minutes." />
      <Stepper steps={STEPS} current={step} />

      {step === 0 && (
        <section className="card" aria-labelledby="details-heading">
          <h2 id="details-heading" className="section-title">
            Your details
          </h2>
          {profile.data && !editingProfile ? (
            <div className="stack">
              <dl className={styles.summary}>
                <div>
                  <dt>Name</dt>
                  <dd>{profile.data.fullName}</dd>
                </div>
                <div>
                  <dt>Email</dt>
                  <dd>{profile.data.email}</dd>
                </div>
                <div>
                  <dt>Phone</dt>
                  <dd>{profile.data.phone}</dd>
                </div>
                <div>
                  <dt>Address</dt>
                  <dd>
                    {profile.data.addressLine}, {profile.data.city}
                  </dd>
                </div>
              </dl>
              <div className="form-actions">
                <button
                  type="button"
                  className="button button--secondary"
                  onClick={() => setEditingProfile(true)}
                >
                  Edit details
                </button>
                <button type="button" className="button" onClick={() => setStep(1)}>
                  These are correct, continue
                </button>
              </div>
            </div>
          ) : (
            <>
              <p className="muted">
                We need a few details to verify your identity. You only have to do this once.
              </p>
              <ProfileForm
                profile={profile.data}
                submitLabel="Save and continue"
                onSaved={() => {
                  setEditingProfile(false);
                  setStep(1);
                }}
              />
            </>
          )}
        </section>
      )}

      {step === 1 && (
        <section className="card stack" aria-labelledby="account-heading">
          <h2 id="account-heading" className="section-title">
            Choose your account
          </h2>
          <fieldset className={styles.products}>
            <legend className="visually-hidden">Account type</legend>
            {(types.data ?? []).map((type) => (
              <label
                key={type.code}
                className={styles.product}
                data-selected={type.code === typeCode}
              >
                <input
                  type="radio"
                  name="accountType"
                  value={type.code}
                  checked={type.code === typeCode}
                  onChange={() => setApplication((a) => ({ ...a, accountTypeCode: type.code }))}
                />
                <span className={styles.productName}>{type.name}</span>
                <span className="muted small">{PRODUCT_BLURBS[type.category]}</span>
              </label>
            ))}
          </fieldset>
          {types.isError && (
            <p className="form-error" role="alert">
              {errorDetail(types.error, 'Account types could not be loaded.')}
            </p>
          )}
          <div className="form-grid">
            <div className="field">
              <label htmlFor="currency">Currency</label>
              <select
                id="currency"
                value={application.currency}
                onChange={(e) => setApplication((a) => ({ ...a, currency: e.target.value }))}
              >
                {SUPPORTED_CURRENCIES.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="branch">Home branch</label>
              <select
                id="branch"
                value={branchCode}
                onChange={(e) => setApplication((a) => ({ ...a, branchCode: e.target.value }))}
              >
                {(branches.data ?? []).map((b) => (
                  <option key={b.code} value={b.code}>
                    {b.name} ({b.city})
                  </option>
                ))}
              </select>
            </div>
          </div>
          <div className="form-actions">
            <button type="button" className="button button--secondary" onClick={() => setStep(0)}>
              Back
            </button>
            <button
              type="button"
              className="button"
              disabled={!typeCode || !branchCode}
              onClick={() => setStep(2)}
            >
              Continue
            </button>
          </div>
        </section>
      )}

      {step === 2 && (
        <section className="card stack" aria-labelledby="review-heading">
          <h2 id="review-heading" className="section-title">
            Review and submit
          </h2>
          <dl className={styles.summary}>
            <div>
              <dt>Account</dt>
              <dd>{typeName}</dd>
            </div>
            <div>
              <dt>Currency</dt>
              <dd>{application.currency}</dd>
            </div>
            <div>
              <dt>Home branch</dt>
              <dd>{branch ? `${branch.name} (${branch.city})` : branchCode}</dd>
            </div>
            <div>
              <dt>Account holder</dt>
              <dd>{profile.data?.fullName}</dd>
            </div>
          </dl>
          <p className="muted small" style={{ margin: 0 }}>
            By submitting you confirm your details are accurate. A member of staff at the branch
            reviews your application; we notify you as soon as it is decided.
          </p>
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
          <div className="form-actions">
            <button type="button" className="button button--secondary" onClick={() => setStep(1)}>
              Back
            </button>
            <button
              type="button"
              className="button"
              disabled={apply.isPending || closed}
              onClick={() => void submit()}
            >
              {apply.isPending ? 'Submitting…' : 'Submit application'}
            </button>
          </div>
        </section>
      )}
    </>
  );
}

const PRODUCT_BLURBS: Record<string, string> = {
  Savings: 'For money you want to keep aside.',
  Current: 'For everyday payments and transfers.',
  Salary: 'For receiving your pay.',
};
