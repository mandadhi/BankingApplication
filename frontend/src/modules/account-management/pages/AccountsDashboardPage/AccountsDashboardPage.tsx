import { useMemo, useState } from 'react';
import { ApiError } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { humanize } from '@/shared/lib/humanize';
import { AccountTable } from '../../components/AccountTable/AccountTable';
import { StatusFilter } from '../../components/StatusFilter/StatusFilter';
import { useAccounts } from '../../hooks/useAccounts';
import type { AccountListFilter, AccountStatus } from '../../types/account';
import styles from './AccountsDashboardPage.module.css';

const INITIAL_FILTER: AccountListFilter = { status: null, branchCode: null, page: 1, pageSize: 20 };

/**
 * Account Management dashboard: lists the accounts the signed-in user may see, as decided by the API
 * (assigned branches for staff, the whole bank for global roles). Rows open the staff account view.
 */
export function AccountsDashboardPage() {
  const [filter, setFilter] = useState<AccountListFilter>(INITIAL_FILTER);
  const query = useAccounts(filter);

  const accounts = useMemo(() => query.data?.items ?? [], [query.data]);
  const totalPages = query.data?.totalPages ?? 0;
  /** Status counts for the visible page (a server-side summary endpoint is future work). */
  const statusCounts = useMemo(() => {
    const counts = new Map<AccountStatus, number>();
    for (const account of accounts) {
      counts.set(account.status, (counts.get(account.status) ?? 0) + 1);
    }
    return [...counts];
  }, [accounts]);

  const filterByStatus = (status: AccountStatus | null) =>
    setFilter((f) => ({ ...f, status, page: 1 }));
  const goToPage = (page: number) => {
    if (page >= 1 && (totalPages === 0 || page <= totalPages)) {
      setFilter((f) => ({ ...f, page }));
    }
  };

  function renderResults() {
    if (query.isPending || (query.isError && query.isFetching)) {
      return <StateMessage state="loading" message="Loading accounts…" />;
    }
    if (query.isError) {
      const detail = query.error instanceof ApiError ? query.error.detail : null;
      return (
        <StateMessage
          state="error"
          message={detail ?? 'Accounts could not be loaded.'}
          onRetry={() => void query.refetch()}
        />
      );
    }
    if (accounts.length === 0) {
      return <StateMessage state="empty" message="No accounts match the current filter." />;
    }
    return (
      <>
        <AccountTable accounts={accounts} linkTo={(a) => `/accounts/${a.accountId}`} />
        <nav className={styles.pager} aria-label="Pagination">
          <button
            type="button"
            className="button button--secondary"
            disabled={filter.page <= 1}
            onClick={() => goToPage(filter.page - 1)}
          >
            Previous
          </button>
          <span>
            Page {filter.page} of {totalPages}
          </span>
          <button
            type="button"
            className="button button--secondary"
            disabled={filter.page >= totalPages}
            onClick={() => goToPage(filter.page + 1)}
          >
            Next
          </button>
        </nav>
      </>
    );
  }

  return (
    <>
      <PageHeader heading="Accounts" description="Accounts within your access scope." />

      <section className={styles.summary} aria-label="Status summary for this page">
        <div className={styles.card}>
          <span className={styles.value}>{query.data?.totalCount ?? 0}</span>
          <span className={styles.label}>Accounts in scope</span>
        </div>
        {statusCounts.map(([status, count]) => (
          <div key={status} className={styles.card}>
            <span className={styles.value}>{count}</span>
            <span className={styles.label}>{humanize(status)} (this page)</span>
          </div>
        ))}
      </section>

      <StatusFilter selected={filter.status} onChange={filterByStatus} />

      {renderResults()}
    </>
  );
}
