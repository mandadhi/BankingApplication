import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { TransactionTabs } from '@/modules/transaction-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { TransferTable } from '../../components/TransferTable/TransferTable';
import { useTransfers } from '../../hooks/useTransfers';

const PAGE_SIZE = 20;

/** Customer: every transfer they made, with live status. */
export function ActivityPage() {
  const [page, setPage] = useState(1);
  const transfers = useTransfers(
    { status: null, type: null, accountId: null, page, pageSize: PAGE_SIZE },
    { live: true },
  );
  const totalPages = transfers.data?.totalPages ?? 0;

  return (
    <>
      <PageHeader
        heading="Transactions"
        description="Your transfers and where they are. This page updates on its own."
      />
      <TransactionTabs />
      {transfers.isPending ? (
        <StateMessage state="loading" message="Loading activity…" />
      ) : transfers.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(transfers.error, 'Activity could not be loaded.')}
          onRetry={() => void transfers.refetch()}
        />
      ) : transfers.data.items.length === 0 ? (
        <StateMessage state="empty" message="You haven't sent any money yet." />
      ) : (
        <>
          <TransferTable transfers={transfers.data.items} audience="customer" />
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
                onClick={() => setPage((p) => p - 1)}
              >
                Newer
              </button>
              <span className="small">
                Page {page} of {totalPages}
              </span>
              <button
                type="button"
                className="button button--secondary button--small"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Older
              </button>
            </nav>
          )}
        </>
      )}
    </>
  );
}
