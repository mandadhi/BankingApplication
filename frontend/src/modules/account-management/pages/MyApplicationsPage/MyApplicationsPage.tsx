import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { ApplicationTracker } from '../../components/ApplicationTracker/ApplicationTracker';
import { CloseAccount, ClosureStatus } from '../../components/CloseAccount/CloseAccount';
import { useAccount, useAccounts } from '../../hooks/useAccounts';
import { ACCOUNT_TYPE_NAMES, type AccountSummary } from '../../types/account';
import styles from './MyApplicationsPage.module.css';

const FILTER = { status: null, branchCode: null, page: 1, pageSize: 100 } as const;

/** Customer: the progress of their account applications, newest first. Updates live when a decision is made. */
export function MyApplicationsPage() {
  const accounts = useAccounts(FILTER, { live: true });

  return (
    <>
      <PageHeader
        heading="My applications"
        description="Follow your account requests. We update this page as soon as there is news."
        actions={
          <Link className="button" to="/accounts/open">
            Open an account
          </Link>
        }
      />
      {accounts.isPending ? (
        <StateMessage state="loading" message="Loading your applications…" />
      ) : accounts.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(accounts.error, 'Your applications could not be loaded.')}
          onRetry={() => void accounts.refetch()}
        />
      ) : accounts.data.items.length === 0 ? (
        <StateMessage state="empty" message="You haven't applied for an account yet." />
      ) : (
        <ul className={styles.list}>
          {[...accounts.data.items]
            .sort((a, b) => b.requestedAtUtc.localeCompare(a.requestedAtUtc))
            .map((account) => (
              <ApplicationCard key={account.accountId} account={account} />
            ))}
        </ul>
      )}
    </>
  );
}

function ApplicationCard({ account }: { readonly account: AccountSummary }) {
  const decided = account.status !== 'PendingApproval';
  // The decision date and any reason are only on the details; load them once a decision exists.
  const details = useAccount(decided ? account.accountId : undefined);
  const decision = details.data?.statusHistory.find((h) => h.fromStatus === 'PendingApproval');
  const name = ACCOUNT_TYPE_NAMES[account.accountTypeCode] ?? account.accountTypeCode;

  return (
    <li className="card stack">
      <div className="spread">
        <div>
          <div className={styles.title}>
            {name} · {account.currency}
          </div>
          <div className="muted small mono">{account.maskedAccountNumber}</div>
        </div>
        {account.status === 'Active' && (
          <Link
            className="button button--secondary button--small"
            to={`/money/accounts/${account.accountId}`}
          >
            View account
          </Link>
        )}
      </div>
      <ApplicationTracker
        status={account.status}
        submittedAtUtc={account.requestedAtUtc}
        decidedAtUtc={decision?.changedAtUtc ?? null}
      />
      {account.status === 'PendingApproval' && (
        <p className={styles.note}>
          Our team is reviewing your application. No action is needed from you.
        </p>
      )}
      {account.status === 'Rejected' && (
        <p className={styles.declined}>
          We couldn&apos;t approve this application
          {decision?.reason ? `: ${decision.reason}` : '.'} Contact your branch if you have
          questions.
        </p>
      )}
      {account.status === 'Active' && (
        <p className={styles.approved}>Your account is open and ready to use.</p>
      )}
      {details.data && (
        <>
          <ClosureStatus account={details.data} />
          <CloseAccount account={details.data} />
        </>
      )}
    </li>
  );
}
