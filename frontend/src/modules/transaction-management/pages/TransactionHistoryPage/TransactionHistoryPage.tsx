import { useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { useAccounts } from '@/modules/account-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { TransactionTabs } from '../../components/Tabs/Tabs';
import { TransactionTable } from '../../components/TransactionTable/TransactionTable';
import { useTransactions } from '../../hooks/useTransactions';
import { DEFAULT_FILTER, TYPE_LABELS } from '../../lib/transactions';
import {
  TRANSACTION_STATUSES,
  TRANSACTION_TYPES,
  type TransactionListFilter,
  type TransactionSort,
  type TransactionStatus,
  type TransactionType,
} from '../../types/transaction';
import styles from '../page.module.css';

const ACCOUNTS = { status: null, branchCode: null, page: 1, pageSize: 100 } as const;

/** Every transaction the user may see, with search, filters, sorting and pages. */
export function TransactionHistoryPage() {
  const [filter, setFilter] = useState<TransactionListFilter>(DEFAULT_FILTER);
  const [reference, setReference] = useState('');
  const transactions = useTransactions(filter);
  const accounts = useAccounts(ACCOUNTS);
  const totalPages = transactions.data?.totalPages ?? 0;
  const change = (next: Partial<TransactionListFilter>) =>
    setFilter((f) => ({ ...f, page: 1, ...next }));

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    change({ reference: reference.trim() || null });
  }

  function sortBy(sort: TransactionSort) {
    change({ sort, descending: filter.sort === sort ? !filter.descending : true });
  }

  return (
    <>
      <PageHeader heading="Transaction history" description="Dates are UTC days." />
      <TransactionTabs />
      <div className={styles.page}>
        <form className="card grid-auto" onSubmit={search} aria-label="Filters">
          <div className="field">
            <label htmlFor="f-reference">Reference</label>
            <div className="row" style={{ flexWrap: 'nowrap' }}>
              <input
                id="f-reference"
                type="search"
                maxLength={24}
                placeholder="TXN…"
                value={reference}
                onChange={(e) => setReference(e.target.value)}
              />
              <button type="submit" className="button button--secondary">
                Search
              </button>
            </div>
          </div>
          <div className="field">
            <label htmlFor="f-type">Type</label>
            <select
              id="f-type"
              value={filter.type ?? ''}
              onChange={(e) => change({ type: (e.target.value || null) as TransactionType | null })}
            >
              <option value="">All types</option>
              {TRANSACTION_TYPES.map((t) => (
                <option key={t} value={t}>
                  {TYPE_LABELS[t]}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="f-status">Status</label>
            <select
              id="f-status"
              value={filter.status ?? ''}
              onChange={(e) =>
                change({ status: (e.target.value || null) as TransactionStatus | null })
              }
            >
              <option value="">All statuses</option>
              {TRANSACTION_STATUSES.map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="f-account">Account</label>
            <select
              id="f-account"
              value={filter.accountId ?? ''}
              onChange={(e) => change({ accountId: e.target.value || null })}
            >
              <option value="">All accounts</option>
              {accounts.data?.items.map((a) => (
                <option key={a.accountId} value={a.accountId}>
                  {a.maskedAccountNumber} · {a.currency}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="f-from">From</label>
            <input
              id="f-from"
              type="date"
              max={filter.to ?? undefined}
              value={filter.from ?? ''}
              onChange={(e) => change({ from: e.target.value || null })}
            />
          </div>
          <div className="field">
            <label htmlFor="f-to">To</label>
            <input
              id="f-to"
              type="date"
              min={filter.from ?? undefined}
              value={filter.to ?? ''}
              onChange={(e) => change({ to: e.target.value || null })}
            />
          </div>
          <div className="field" style={{ alignContent: 'end' }}>
            <button
              type="button"
              className="button button--secondary"
              onClick={() => {
                setReference('');
                setFilter(DEFAULT_FILTER);
              }}
            >
              Clear filters
            </button>
          </div>
        </form>

        {transactions.isPending ? (
          <StateMessage state="loading" message="Loading transactions…" />
        ) : transactions.isError ? (
          <StateMessage
            state="error"
            message={errorDetail(transactions.error, 'Transactions could not be loaded.')}
            onRetry={() => void transactions.refetch()}
          />
        ) : transactions.data.items.length === 0 ? (
          <StateMessage state="empty" message="No transactions match." />
        ) : (
          <>
            <TransactionTable
              transactions={transactions.data.items}
              caption="Transactions"
              sorting={{ sort: filter.sort, descending: filter.descending, onSort: sortBy }}
            />
            <nav className="spread" aria-label="Pagination">
              <span className="small muted">
                {transactions.data.totalCount === 1
                  ? '1 transaction'
                  : `${transactions.data.totalCount} transactions`}
              </span>
              <div className="row">
                <button
                  type="button"
                  className="button button--secondary button--small"
                  disabled={filter.page <= 1}
                  onClick={() => change({ page: filter.page - 1 })}
                >
                  Previous
                </button>
                <span className="small">
                  Page {filter.page} of {totalPages}
                </span>
                <button
                  type="button"
                  className="button button--secondary button--small"
                  disabled={filter.page >= totalPages}
                  onClick={() => change({ page: filter.page + 1 })}
                >
                  Next
                </button>
              </div>
            </nav>
          </>
        )}
      </div>
    </>
  );
}
