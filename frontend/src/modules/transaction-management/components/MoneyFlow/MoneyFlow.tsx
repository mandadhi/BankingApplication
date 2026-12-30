import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { useAccounts } from '@/modules/account-management';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatMoney } from '@/shared/lib/formatMoney';
import { useMoneyFlow, useTransactions } from '../../hooks/useTransactions';
import { periodLabel, periodRange, shiftPeriod } from '../../lib/periods';
import { DEFAULT_FILTER, utcDay } from '../../lib/transactions';
import { FLOW_PERIODS, type FlowPeriod, type MoneyFlow as Flow } from '../../types/transaction';
import styles from '../../pages/page.module.css';
import { FlowChart } from '../FlowChart/FlowChart';
import { TransactionTable } from '../TransactionTable/TransactionTable';

const PERIOD_LABELS: Record<FlowPeriod, string> = {
  Month: 'Monthly',
  Quarter: 'Quarterly',
  Year: 'Yearly',
};
const PAGE_SIZE = 10;

interface MoneyFlowProps {
  /** Whose money. Employees must say; customers see their own, auditors the whole bank. */
  readonly customerId?: string;
  /** Whether "credited" and "debited" can be told per transaction: only from one customer's point of view. */
  readonly perspective: 'customer' | 'bank';
}

/** Credited and debited in one calendar month, quarter or year, with that period's transactions. */
export function MoneyFlow({ customerId, perspective }: MoneyFlowProps) {
  const [period, setPeriod] = useState<FlowPeriod>('Month');
  const [day, setDay] = useState(() => utcDay());
  const [accountId, setAccountId] = useState('');
  const [page, setPage] = useState(1);
  const subject = { customerId: customerId ?? null, accountId: accountId || null };
  const range = periodRange(period, day);

  const accounts = useAccounts(
    {
      status: null,
      branchCode: null,
      page: 1,
      pageSize: 100,
      ...(customerId ? { customerId } : {}),
    },
    { enabled: perspective === 'customer' },
  );
  const flow = useMoneyFlow(period, range.from, subject);
  const transactions = useTransactions({
    ...DEFAULT_FILTER,
    ...range,
    ...subject,
    page,
    pageSize: PAGE_SIZE,
  });

  const own = accounts.data?.items ?? [];
  const ownIds =
    perspective === 'bank' || !accounts.data
      ? undefined
      : new Set(accountId ? [accountId] : own.map((a) => a.accountId));
  const totalPages = transactions.data?.totalPages ?? 0;
  const label = periodLabel(period, day);

  function show(nextPeriod: FlowPeriod, nextDay: string) {
    setPeriod(nextPeriod);
    setDay(nextDay);
    setPage(1);
  }

  return (
    <div className={styles.page}>
      <div className="spread">
        <div className="row" role="group" aria-label="View">
          {FLOW_PERIODS.map((p) => (
            <button
              key={p}
              type="button"
              className={p === period ? 'button' : 'button button--secondary'}
              aria-pressed={p === period}
              onClick={() => show(p, utcDay())}
            >
              {PERIOD_LABELS[p]}
            </button>
          ))}
        </div>
        {own.length > 1 && (
          <div className="field">
            <label htmlFor="flow-account">Account</label>
            <select
              id="flow-account"
              value={accountId}
              onChange={(e) => {
                setAccountId(e.target.value);
                setPage(1);
              }}
            >
              <option value="">All accounts</option>
              {own.map((a) => (
                <option key={a.accountId} value={a.accountId}>
                  {a.maskedAccountNumber} · {a.currency}
                </option>
              ))}
            </select>
          </div>
        )}
      </div>

      <div className="row">
        <button
          type="button"
          className="button button--secondary button--small"
          aria-label="Previous period"
          onClick={() => show(period, shiftPeriod(period, day, -1))}
        >
          ‹
        </button>
        <h2 className="section-title" style={{ margin: 0 }} aria-live="polite">
          {label}
        </h2>
        <button
          type="button"
          className="button button--secondary button--small"
          aria-label="Next period"
          disabled={range.to >= utcDay()}
          onClick={() => show(period, shiftPeriod(period, day, 1))}
        >
          ›
        </button>
      </div>

      {flow.isPending ? (
        <StateMessage state="loading" message="Loading totals…" />
      ) : flow.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(flow.error, 'Totals could not be loaded.')}
          onRetry={() => void flow.refetch()}
        />
      ) : flow.data.currencies.length === 0 ? (
        <StateMessage state="empty" message={`No money moved in ${label}.`} />
      ) : (
        <Totals flow={flow.data} />
      )}

      <section aria-labelledby="flow-transactions">
        <h2 id="flow-transactions" className="section-title">
          Transactions in {label}
        </h2>
        {transactions.isPending ? (
          <StateMessage state="loading" message="Loading transactions…" />
        ) : transactions.isError ? (
          <StateMessage
            state="error"
            message={errorDetail(transactions.error, 'Transactions could not be loaded.')}
            onRetry={() => void transactions.refetch()}
          />
        ) : transactions.data.items.length === 0 ? (
          <StateMessage state="empty" message="No transactions in this period." />
        ) : (
          <>
            <TransactionTable
              transactions={transactions.data.items}
              caption={`Transactions in ${label}`}
              ownAccountIds={ownIds}
            />
            {totalPages > 1 && (
              <nav
                className="row"
                aria-label="Pagination"
                style={{ justifyContent: 'flex-end', marginBlockStart: 'var(--space-3)' }}
              >
                <button
                  type="button"
                  className="button button--secondary button--small"
                  disabled={page <= 1}
                  onClick={() => setPage(page - 1)}
                >
                  Previous
                </button>
                <span className="small">
                  Page {page} of {totalPages}
                </span>
                <button
                  type="button"
                  className="button button--secondary button--small"
                  disabled={page >= totalPages}
                  onClick={() => setPage(page + 1)}
                >
                  Next
                </button>
              </nav>
            )}
          </>
        )}
      </section>
    </div>
  );
}

function Totals({ flow }: { readonly flow: Flow }) {
  const [chosen, setChosen] = useState<string | null>(null);
  const current = flow.currencies.find((c) => c.currency === chosen) ?? flow.currencies[0];
  const { currency, credited, debited, net } = current;
  const times = (count: number) => (count === 1 ? '1 entry' : `${count} entries`);

  return (
    <>
      {flow.currencies.length > 1 && (
        <div className="field" style={{ maxInlineSize: '12rem' }}>
          <label htmlFor="flow-currency">Currency</label>
          <select id="flow-currency" value={currency} onChange={(e) => setChosen(e.target.value)}>
            {flow.currencies.map((c) => (
              <option key={c.currency}>{c.currency}</option>
            ))}
          </select>
        </div>
      )}
      <section className="grid-auto" aria-label={`Totals in ${currency}`}>
        <KpiTile
          label="Credited (money in)"
          value={formatMoney(credited.amount, currency)}
          hint={times(credited.count)}
          icon="↓"
          tone="success"
        />
        <KpiTile
          label="Debited (money out)"
          value={formatMoney(debited.amount, currency)}
          hint={times(debited.count)}
          icon="↑"
          tone="warning"
        />
        <KpiTile label="Difference" value={formatMoney(net, currency)} icon="=" />
      </section>
      <section className="card" aria-labelledby="flow-chart">
        <h2 id="flow-chart" className="section-title">
          Credited and debited per {flow.period === 'Month' ? 'day' : 'month'} ({currency})
        </h2>
        <FlowChart
          period={flow.period}
          day={flow.from}
          currency={currency}
          buckets={flow.buckets}
        />
      </section>
    </>
  );
}
