import { errorDetail } from '@/core/http';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { humanize } from '@/shared/lib/humanize';
import { BranchPerformanceTable } from '../../components/BranchPerformanceTable/BranchPerformanceTable';
import { useInsights } from '../../hooks/useOperations';
import styles from './InsightsPage.module.css';

const STATUS_COLORS: Readonly<Record<string, string>> = {
  Active: 'var(--color-success)',
  PendingApproval: '#f0a43a',
  Frozen: 'var(--color-info)',
  Closed: '#9aa3b5',
  Rejected: 'var(--color-danger)',
};

/** Bank admin's executive view: customers, people, accounts, money movement, work and targets. Live. */
export function InsightsPage() {
  const insights = useInsights();

  if (insights.isPending) {
    return <StateMessage state="loading" message="Loading insights…" />;
  }
  if (insights.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(insights.error, 'Insights could not be loaded.')}
        onRetry={() => void insights.refetch()}
      />
    );
  }

  const data = insights.data;
  const statusEntries = Object.entries(data.accounts.byStatus);
  const statusTotal = statusEntries.reduce((sum, [, n]) => sum + n, 0);
  const roleEntries = Object.entries(data.employees.byRole);

  return (
    <>
      <PageHeader
        heading="Bank insights"
        description={`Everything happening across the bank. Updated ${formatDateTime(data.asOfUtc)}.`}
      />

      <section className="grid-auto" aria-label="Key figures">
        <KpiTile
          label="Customers"
          value={data.customers.total}
          hint={`+${data.customers.newThisMonth} this month · ${data.customers.verified} verified`}
          icon="👤"
          tone="primary"
        />
        <KpiTile
          label="Employees"
          value={data.employees.total}
          hint={roleEntries.map(([role, n]) => `${n} ${humanize(role).toLowerCase()}`).join(' · ')}
          icon="👥"
        />
        <KpiTile
          label="Accounts"
          value={data.accounts.total}
          hint={`${data.accounts.openedThisMonth} opened this month`}
          icon="▤"
          tone="success"
        />
        <KpiTile
          label="Pending approvals"
          value={data.accounts.pendingApproval}
          hint="Account applications awaiting review"
          icon="⏳"
          tone="warning"
        />
        <KpiTile
          label="Transfers today"
          value={data.transfers.today}
          hint={`${data.transfers.thisMonth} this month`}
          icon="⇄"
          tone="primary"
        />
        <KpiTile
          label="Transfers to review"
          value={data.transfers.pendingReview}
          hint={`${data.transfers.failedOrReturned} failed or returned this month`}
          icon="⚑"
          tone={data.transfers.pendingReview > 0 ? 'warning' : 'neutral'}
        />
        <KpiTile
          label="Open tasks"
          value={data.tasks.open}
          hint={`${data.tasks.inProgress} in progress · ${data.tasks.completedToday} done today`}
          icon="☰"
        />
        <KpiTile
          label="Avg. task time"
          value={`${Math.round(data.tasks.averageCompletionMinutes)} min`}
          hint="From creation to completion"
          icon="⏱"
        />
      </section>

      <div className="grid-2" style={{ marginBlock: 'var(--space-5)' }}>
        <section className="card" aria-labelledby="accounts-status-heading">
          <h2 id="accounts-status-heading" className="section-title">
            Accounts by status
          </h2>
          {statusTotal === 0 ? (
            <p className="muted">No accounts yet.</p>
          ) : (
            <>
              <div className={styles.stacked} role="img" aria-label="Accounts by status">
                {statusEntries.map(([status, n]) => (
                  <span
                    key={status}
                    style={{
                      inlineSize: `${(n / statusTotal) * 100}%`,
                      background: STATUS_COLORS[status] ?? '#9aa3b5',
                    }}
                  />
                ))}
              </div>
              <ul className={styles.legend}>
                {statusEntries.map(([status, n]) => (
                  <li key={status}>
                    <span
                      className={styles.swatch}
                      style={{ background: STATUS_COLORS[status] ?? '#9aa3b5' }}
                      aria-hidden="true"
                    />
                    {humanize(status)} <strong>{n}</strong>
                  </li>
                ))}
              </ul>
            </>
          )}
        </section>

        <section className="card" aria-labelledby="volume-heading">
          <h2 id="volume-heading" className="section-title">
            Money moved this month
          </h2>
          {data.transfers.volumeThisMonth.length === 0 ? (
            <p className="muted">No completed transfers this month.</p>
          ) : (
            <ul className={styles.volumes}>
              {data.transfers.volumeThisMonth.map((v) => (
                <li key={v.currency}>
                  <span className="muted">{v.currency}</span>
                  <span className="amount">{formatMoney(v.amount, v.currency)}</span>
                </li>
              ))}
            </ul>
          )}
          <p className="muted small" style={{ marginBlockEnd: 0 }}>
            {Object.entries(data.transfers.byType)
              .map(([type, n]) => `${n} ${humanize(type).toLowerCase()}`)
              .join(' · ') || 'No transfers'}{' '}
            this month
          </p>
        </section>
      </div>

      <h2 className="section-title">Branch targets — {data.month}</h2>
      {data.branches.length === 0 ? (
        <StateMessage state="empty" message="No branches configured." />
      ) : (
        <BranchPerformanceTable rows={data.branches} />
      )}
    </>
  );
}
