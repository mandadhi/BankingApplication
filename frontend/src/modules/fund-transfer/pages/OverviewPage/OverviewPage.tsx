import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { useAccounts } from '@/modules/account-management';
import { useMyProfile } from '@/modules/customer-management';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { AccountCard } from '../../components/AccountCard/AccountCard';
import { TransferTable } from '../../components/TransferTable/TransferTable';
import { useTransfers } from '../../hooks/useTransfers';
import styles from './OverviewPage.module.css';

const ACCOUNTS = { status: null, branchCode: null, page: 1, pageSize: 50 } as const;
const RECENT = { status: null, type: null, accountId: null, page: 1, pageSize: 5 } as const;

function greeting(now = new Date()): string {
  const hour = now.getHours();
  return hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening';
}

/** Customer home: balances, quick actions, applications in progress and recent activity. */
export function OverviewPage() {
  const profile = useMyProfile();
  const accounts = useAccounts(ACCOUNTS, { live: true });
  const recent = useTransfers(RECENT, { live: true });

  const all = accounts.data?.items ?? [];
  const usable = all.filter((a) => a.status === 'Active' || a.status === 'Frozen');
  const inReview = all.filter((a) => a.status === 'PendingApproval').length;
  const firstName = profile.data?.firstName;

  return (
    <>
      <section className={styles.hero}>
        <div>
          <h1 className={styles.title}>
            {greeting()}
            {firstName ? `, ${firstName}` : ''}
          </h1>
          <p className={styles.subtitle}>Here&apos;s what&apos;s happening with your money.</p>
        </div>
        <div className={styles.quick}>
          <Link className="button" to="/money/send">
            ⇄ Send money
          </Link>
          <Link className="button button--secondary" to="/accounts/open">
            ＋ Open account
          </Link>
        </div>
      </section>

      {profile.data === null && (
        <div className={styles.banner} role="status">
          <span>Complete your profile to open your first account.</span>
          <Link className="button button--small" to="/accounts/open">
            Get started
          </Link>
        </div>
      )}

      {profile.data &&
        profile.data.status !== 'Closed' &&
        profile.data.kycStatus !== 'Verified' && (
          <div className={styles.banner} role="status">
            <span>Verify your identity to use everything we offer.</span>
            <Link className="button button--secondary button--small" to="/customers/onboarding">
              Verify now
            </Link>
          </div>
        )}

      {inReview > 0 && (
        <div className={styles.banner} role="status">
          <span>
            {inReview === 1
              ? 'Your account application is being reviewed.'
              : `${inReview} account applications are being reviewed.`}
          </span>
          <Link className="button button--secondary button--small" to="/accounts/my-applications">
            Track progress
          </Link>
        </div>
      )}

      <h2 className="section-title">Your accounts</h2>
      {accounts.isPending ? (
        <StateMessage state="loading" message="Loading your accounts…" />
      ) : accounts.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(accounts.error, 'Your accounts could not be loaded.')}
          onRetry={() => void accounts.refetch()}
        />
      ) : usable.length === 0 ? (
        <StateMessage
          state="empty"
          message={
            inReview > 0
              ? 'Your first account will appear here as soon as it is approved.'
              : "You don't have an account yet. Open one in a couple of minutes."
          }
        />
      ) : (
        <div className={styles.accounts}>
          {usable.map((account) => (
            <AccountCard key={account.accountId} account={account} />
          ))}
        </div>
      )}

      <div className="spread" style={{ marginBlock: 'var(--space-6) var(--space-3)' }}>
        <h2 className="section-title" style={{ margin: 0 }}>
          Recent activity
        </h2>
        <Link to="/money/activity">See all</Link>
      </div>
      {recent.isPending ? (
        <StateMessage state="loading" message="Loading activity…" />
      ) : recent.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(recent.error, 'Activity could not be loaded.')}
          onRetry={() => void recent.refetch()}
        />
      ) : recent.data.items.length === 0 ? (
        <StateMessage state="empty" message="No transfers yet." />
      ) : (
        <TransferTable transfers={recent.data.items} audience="customer" />
      )}
    </>
  );
}
