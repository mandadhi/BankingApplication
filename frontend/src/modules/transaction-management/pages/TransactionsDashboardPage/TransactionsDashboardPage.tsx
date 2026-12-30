import { useState } from 'react';
import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { ProgressBar } from '@/shared/components/ProgressBar/ProgressBar';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatMoney } from '@/shared/lib/formatMoney';
import { TransactionTabs } from '../../components/Tabs/Tabs';
import { TransactionTable } from '../../components/TransactionTable/TransactionTable';
import { VolumeChart } from '../../components/VolumeChart/VolumeChart';
import { useTransactions, useTransactionSummary } from '../../hooks/useTransactions';
import { DEFAULT_FILTER, TRANSACTION_TONES, utcDay } from '../../lib/transactions';
import { type TransactionStatus, type TransactionSummary } from '../../types/transaction';
import styles from '../page.module.css';

const PERIODS = [7, 30, 90] as const;
const RECENT = { ...DEFAULT_FILTER, pageSize: 8 };

/** Totals, daily volume, status distribution and the latest transactions the user may see. */
export function TransactionsDashboardPage() {
  const [period, setPeriod] = useState<number>(30);
  const summary = useTransactionSummary(utcDay(period - 1), utcDay());
  const recent = useTransactions(RECENT);

  return (
    <>
      <PageHeader
        heading="Transactions"
        description="Deposits, withdrawals and transfers. Days are counted in UTC."
      />
      <TransactionTabs />
      <div className={styles.page}>
        <div className="field" style={{ maxInlineSize: '12rem' }}>
          <label htmlFor="period">Period</label>
          <select id="period" value={period} onChange={(e) => setPeriod(Number(e.target.value))}>
            {PERIODS.map((days) => (
              <option key={days} value={days}>
                Last {days} days
              </option>
            ))}
          </select>
        </div>
        {summary.isPending ? (
          <StateMessage state="loading" message="Loading totals…" />
        ) : summary.isError ? (
          <StateMessage
            state="error"
            message={errorDetail(summary.error, 'Totals could not be loaded.')}
            onRetry={() => void summary.refetch()}
          />
        ) : (
          <Summary summary={summary.data} />
        )}

        <section aria-labelledby="recent-heading">
          <div className="spread">
            <h2 id="recent-heading" className="section-title">
              Recent transactions
            </h2>
            <Link to="/transactions/history">See all</Link>
          </div>
          {recent.isPending ? (
            <StateMessage state="loading" message="Loading transactions…" />
          ) : recent.isError ? (
            <StateMessage
              state="error"
              message={errorDetail(recent.error, 'Transactions could not be loaded.')}
              onRetry={() => void recent.refetch()}
            />
          ) : recent.data.items.length === 0 ? (
            <StateMessage state="empty" message="No transactions yet." />
          ) : (
            <TransactionTable
              transactions={recent.data.items}
              caption="Recent transactions, newest first"
            />
          )}
        </section>
      </div>
    </>
  );
}

function Summary({ summary }: { readonly summary: TransactionSummary }) {
  const [chosen, setChosen] = useState<string | null>(null);
  const current = summary.currencies.find((c) => c.currency === chosen) ?? summary.currencies[0];

  return (
    <>
      <section className="grid-auto" aria-label="Transaction counts">
        <KpiTile label="Transactions" value={summary.totalCount} icon="⇅" tone="primary" />
        <KpiTile label="Successful" value={summary.successfulCount} icon="✓" tone="success" />
        <KpiTile
          label="Failed"
          value={summary.failedCount}
          icon="!"
          tone={summary.failedCount > 0 ? 'danger' : 'neutral'}
          hint="Refused; no money moved"
        />
        <KpiTile label="Reversed" value={summary.reversedCount} icon="↶" />
      </section>
      {current && (
        <>
          {summary.currencies.length > 1 && (
            <div className="field" style={{ maxInlineSize: '12rem' }}>
              <label htmlFor="currency">Currency</label>
              <select
                id="currency"
                value={current.currency}
                onChange={(e) => setChosen(e.target.value)}
              >
                {summary.currencies.map((c) => (
                  <option key={c.currency}>{c.currency}</option>
                ))}
              </select>
            </div>
          )}
          <section className="grid-auto" aria-label={`Totals in ${current.currency}`}>
            {(['deposits', 'withdrawals', 'transfers'] as const).map((kind) => (
              <KpiTile
                key={kind}
                label={`Total ${kind}`}
                value={formatMoney(current[kind].amount, current.currency)}
                hint={`${current[kind].count} completed`}
              />
            ))}
          </section>
          <div className="grid-2">
            <section className="card" aria-labelledby="volume-heading">
              <h2 id="volume-heading" className="section-title">
                Volume per day ({current.currency})
              </h2>
              <VolumeChart
                from={summary.from}
                to={summary.to}
                currency={current.currency}
                days={summary.byDate}
              />
            </section>
            <section className="card" aria-labelledby="status-heading">
              <h2 id="status-heading" className="section-title">
                Transactions by status
              </h2>
              <div className="stack">
                {Object.entries(summary.countByStatus).map(([status, count]) => (
                  <div key={status}>
                    <StatusBadge
                      label={status}
                      tone={TRANSACTION_TONES[status as TransactionStatus] ?? 'neutral'}
                    />
                    <ProgressBar value={count} max={summary.totalCount} label={status} />
                  </div>
                ))}
              </div>
            </section>
          </div>
        </>
      )}
    </>
  );
}
