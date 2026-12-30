import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { CustomerProfileCard, useCustomer } from '@/modules/customer-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { ReasonAction } from '../../components/ReasonAction/ReasonAction';
import { useAccount, useAccountLifecycle } from '../../hooks/useAccounts';
import { ACCOUNT_STATUS_TONES } from '../../lib/status';
import { ACCOUNT_TYPE_NAMES } from '../../types/account';

/** Staff: review one application with the applicant's details, then approve or reject it. */
export function ApplicationReviewPage() {
  const { accountId } = useParams();
  const navigate = useNavigate();
  const account = useAccount(accountId);
  const customer = useCustomer(account.data?.customerId);
  const lifecycle = useAccountLifecycle();
  const [error, setError] = useState<string | null>(null);

  async function decide(action: 'approve' | 'reject', reason?: string) {
    setError(null);
    try {
      await lifecycle.mutateAsync({ accountId: accountId!, action, reason });
      notifications.success(
        action === 'approve' ? 'Account approved and activated.' : 'Application rejected.',
      );
      await navigate('/accounts/applications');
    } catch (e) {
      setError(errorDetail(e, 'The decision could not be saved.'));
    }
  }

  const back = (
    <Link className="button button--secondary" to="/accounts/applications">
      Back to applications
    </Link>
  );

  if (account.isPending) {
    return <StateMessage state="loading" message="Loading application…" />;
  }
  if (account.isError) {
    return (
      <>
        <PageHeader heading="Application" actions={back} />
        <StateMessage
          state="error"
          message={errorDetail(account.error, 'The application could not be loaded.')}
          onRetry={() => void account.refetch()}
        />
      </>
    );
  }

  const a = account.data;
  const pending = a.status === 'PendingApproval';

  return (
    <>
      <PageHeader
        heading={`Application · ${ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode}`}
        description={`Requested ${formatDateTime(a.requestedAtUtc)}${a.requestedBy ? ` by ${a.requestedBy}` : ''}`}
        actions={back}
      />

      <div className="stack">
        <section className="card" aria-labelledby="application-heading">
          <div className="spread">
            <h2 id="application-heading" className="section-title" style={{ margin: 0 }}>
              Requested account
            </h2>
            <StatusBadge label={a.status} tone={ACCOUNT_STATUS_TONES[a.status]} />
          </div>
          <dl className="grid-auto" style={{ marginBlockEnd: 0 }}>
            <div>
              <dt className="muted small">Account number</dt>
              <dd className="mono" style={{ margin: 0 }}>
                {a.accountNumber}
              </dd>
            </div>
            <div>
              <dt className="muted small">Product</dt>
              <dd style={{ margin: 0 }}>
                {ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode}
              </dd>
            </div>
            <div>
              <dt className="muted small">Currency</dt>
              <dd style={{ margin: 0 }}>{a.currency}</dd>
            </div>
            <div>
              <dt className="muted small">Branch</dt>
              <dd style={{ margin: 0 }}>{a.branchCode}</dd>
            </div>
          </dl>
        </section>

        {customer.isPending ? (
          <StateMessage state="loading" message="Loading applicant…" />
        ) : customer.isError ? (
          <StateMessage
            state="error"
            message={errorDetail(customer.error, 'The applicant could not be loaded.')}
            onRetry={() => void customer.refetch()}
          />
        ) : (
          <CustomerProfileCard profile={customer.data} />
        )}

        <section className="card" aria-labelledby="decision-heading">
          <h2 id="decision-heading" className="section-title">
            Decision
          </h2>
          {pending ? (
            <div className="stack">
              <p className="muted" style={{ margin: 0 }}>
                Check the applicant&apos;s identity and details. Approving activates the account
                immediately; a different person must approve than the one who submitted it.
              </p>
              {error && (
                <p className="form-error" role="alert">
                  {error}
                </p>
              )}
              <div className="row">
                <button
                  type="button"
                  className="button button--success"
                  disabled={lifecycle.isPending}
                  onClick={() => void decide('approve')}
                >
                  Approve and activate
                </button>
                <ReasonAction
                  label="Reject"
                  confirmLabel="Reject application"
                  busy={lifecycle.isPending}
                  onConfirm={(reason) => void decide('reject', reason)}
                />
              </div>
            </div>
          ) : (
            <p className="muted" style={{ margin: 0 }}>
              This application has already been decided.
            </p>
          )}
        </section>
      </div>
    </>
  );
}
