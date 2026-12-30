import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { humanize } from '@/shared/lib/humanize';
import { TransferTable } from '../../components/TransferTable/TransferTable';
import { useTransfers } from '../../hooks/useTransfers';
import type { TransferListFilter, TransferStatus, TransferType } from '../../types/transfer';

const STATUSES: readonly TransferStatus[] = [
  'PendingReview',
  'Processing',
  'Completed',
  'Rejected',
  'Failed',
  'Returned',
];

/** Staff: transfers in their scope (their branches, or the whole bank). */
export function StaffTransfersPage() {
  const [filter, setFilter] = useState<TransferListFilter>({
    status: null,
    type: null,
    accountId: null,
    page: 1,
    pageSize: 25,
  });
  const transfers = useTransfers(filter, { live: true });
  const totalPages = transfers.data?.totalPages ?? 0;

  return (
    <>
      <PageHeader heading="Transfers" description="Money movements from accounts in your scope." />
      <div className="row" style={{ marginBlockEnd: 'var(--space-4)' }}>
        <div className="field">
          <label htmlFor="transfer-status">Status</label>
          <select
            id="transfer-status"
            value={filter.status ?? ''}
            onChange={(e) =>
              setFilter((f) => ({
                ...f,
                status: (e.target.value || null) as TransferStatus | null,
                page: 1,
              }))
            }
          >
            <option value="">All statuses</option>
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {humanize(s)}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="transfer-type">Type</label>
          <select
            id="transfer-type"
            value={filter.type ?? ''}
            onChange={(e) =>
              setFilter((f) => ({
                ...f,
                type: (e.target.value || null) as TransferType | null,
                page: 1,
              }))
            }
          >
            <option value="">All types</option>
            <option value="Internal">Within the bank</option>
            <option value="Interbank">Other banks</option>
          </select>
        </div>
      </div>
      {transfers.isPending ? (
        <StateMessage state="loading" message="Loading transfers…" />
      ) : transfers.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(transfers.error, 'Transfers could not be loaded.')}
          onRetry={() => void transfers.refetch()}
        />
      ) : transfers.data.items.length === 0 ? (
        <StateMessage state="empty" message="No transfers match the filter." />
      ) : (
        <>
          <TransferTable transfers={transfers.data.items} audience="staff" />
          <nav
            className="row"
            aria-label="Pagination"
            style={{ justifyContent: 'flex-end', marginBlockStart: 'var(--space-3)' }}
          >
            <button
              type="button"
              className="button button--secondary button--small"
              disabled={filter.page <= 1}
              onClick={() => setFilter((f) => ({ ...f, page: f.page - 1 }))}
            >
              Previous
            </button>
            <span className="small">
              Page {filter.page} of {Math.max(totalPages, 1)}
            </span>
            <button
              type="button"
              className="button button--secondary button--small"
              disabled={filter.page >= totalPages}
              onClick={() => setFilter((f) => ({ ...f, page: f.page + 1 }))}
            >
              Next
            </button>
          </nav>
        </>
      )}
    </>
  );
}
