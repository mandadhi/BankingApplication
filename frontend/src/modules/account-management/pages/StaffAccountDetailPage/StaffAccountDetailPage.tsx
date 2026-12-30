import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { CustomerProfileCard, useCustomer } from '@/modules/customer-management';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatMoney } from '@/shared/lib/formatMoney';
import { ClosureDecision } from '../../components/ClosureDecision/ClosureDecision';
import { ReasonAction } from '../../components/ReasonAction/ReasonAction';
import { StatusHistory } from '../../components/StatusHistory/StatusHistory';
import { useAccount, useAccountBalance, useAccountLifecycle } from '../../hooks/useAccounts';
import { ACCOUNT_STATUS_TONES } from '../../lib/status';
import { AccountPermissions, ACCOUNT_TYPE_NAMES } from '../../types/account';

/** Staff view of one account: holder, balance, lifecycle history and the actions the viewer's role allows. */
export function StaffAccountDetailPage() {
  const { accountId } = useParams();
  const permissions = usePermissions();
  const account = useAccount(accountId);
  const transacting = account.data?.status === 'Active' || account.data?.status === 'Frozen';
  const balance = useAccountBalance(accountId, { enabled: transacting });
  const customer = useCustomer(
    permissions.has('customers.read') ? account.data?.customerId : undefined,
  );
  const lifecycle = useAccountLifecycle();
  const [error, setError] = useState<string | null>(null);

  async function act(action: 'approve' | 'freeze' | 'unfreeze', reason?: string) {
    setError(null);
    try {
      await lifecycle.mutateAsync({ accountId: accountId!, action, reason });
      notifications.success(
        action === 'freeze'
          ? 'Account frozen.'
          : action === 'unfreeze'
            ? 'Account unfrozen.'
            : 'Account approved.',
      );
    } catch (e) {
      setError(errorDetail(e, 'The account could not be updated.'));
    }
  }

  if (account.isPending) {
    return <StateMessage state="loading" message="Loading account…" />;
  }
  if (account.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(account.error, 'The account could not be loaded.')}
        onRetry={() => void account.refetch()}
      />
    );
  }

  const a = account.data;
  const canFreeze = permissions.has(AccountPermissions.freeze);

  return (
    <>
      <PageHeader
        heading={ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode}
        description={`Account ${a.accountNumber} · ${a.currency} · branch ${a.branchCode}`}
        actions={
          <>
            {transacting && (
              <Link className="button button--secondary" to={`/money/accounts/${a.accountId}`}>
                Statement
              </Link>
            )}
            <Link className="button button--secondary" to="/accounts">
              All accounts
            </Link>
          </>
        }
      />

      <section className="grid-auto" style={{ marginBlockEnd: 'var(--space-5)' }}>
        <KpiTile
          label="Status"
          value={<StatusBadge label={a.status} tone={ACCOUNT_STATUS_TONES[a.status]} />}
        />
        <KpiTile
          label="Balance"
          tone="primary"
          value={
            balance.data ? formatMoney(balance.data.ledgerBalance, balance.data.currency) : '—'
          }
          hint={
            balance.data
              ? `Available ${formatMoney(balance.data.availableBalance, balance.data.currency)}`
              : undefined
          }
        />
      </section>

      <div className="stack">
        {a.closureRequest?.status === 'Pending' && (
          <ClosureDecision accountId={a.accountId} request={a.closureRequest} />
        )}

        {customer.data && <CustomerProfileCard profile={customer.data} />}

        <section className="card" aria-labelledby="actions-heading">
          <h2 id="actions-heading" className="section-title">
            Actions
          </h2>
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
          <div className="row">
            {a.status === 'PendingApproval' && permissions.has(AccountPermissions.approve) && (
              <Link className="button" to={`/accounts/applications/${a.accountId}`}>
                Review application
              </Link>
            )}
            {a.status === 'Active' && canFreeze && (
              <ReasonAction
                label="Freeze account"
                confirmLabel="Freeze"
                busy={lifecycle.isPending}
                onConfirm={(reason) => void act('freeze', reason)}
              />
            )}
            {a.status === 'Frozen' && canFreeze && (
              <ReasonAction
                label="Unfreeze account"
                confirmLabel="Unfreeze"
                tone="secondary"
                busy={lifecycle.isPending}
                onConfirm={(reason) => void act('unfreeze', reason)}
              />
            )}
            {!(
              a.status === 'PendingApproval' ||
              (canFreeze && (a.status === 'Active' || a.status === 'Frozen'))
            ) && <span className="muted">No actions available for this account.</span>}
          </div>
        </section>

        <section className="card" aria-labelledby="history-heading">
          <h2 id="history-heading" className="section-title">
            History
          </h2>
          <StatusHistory history={a.statusHistory} />
        </section>
      </div>
    </>
  );
}
