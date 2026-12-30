import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { TransferTable } from '../../components/TransferTable/TransferTable';
import { useReviewTransfer, useTransfers } from '../../hooks/useTransfers';
import type { Transfer } from '../../types/transfer';

const FILTER = {
  status: 'PendingReview',
  type: null,
  accountId: null,
  page: 1,
  pageSize: 100,
} as const;

/** Staff: high-value transfers held for review. Approving executes them; rejecting releases nothing. */
export function TransferReviewsPage() {
  const transfers = useTransfers(FILTER, { live: true });
  const review = useReviewTransfer();
  const [rejecting, setRejecting] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string | null>(null);

  async function decide(transfer: Transfer, rejectReason?: string) {
    setError(null);
    try {
      const result = await review.mutateAsync({
        transferId: transfer.transferId,
        reason: rejectReason,
      });
      notifications.success(
        rejectReason === undefined
          ? `Transfer ${transfer.reference} approved (${result.status.toLowerCase()}).`
          : `Transfer ${transfer.reference} rejected.`,
      );
      setRejecting(null);
      setReason('');
    } catch (e) {
      setError(errorDetail(e, 'The review could not be saved.'));
    }
  }

  return (
    <>
      <PageHeader
        heading="Transfer reviews"
        description="Transfers above the bank's review limit wait here for an employee's check before any money moves."
      />
      {error && (
        <p className="form-error" role="alert" style={{ marginBlockEnd: 'var(--space-4)' }}>
          {error}
        </p>
      )}
      {transfers.isPending ? (
        <StateMessage state="loading" message="Loading transfers…" />
      ) : transfers.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(transfers.error, 'Transfers could not be loaded.')}
          onRetry={() => void transfers.refetch()}
        />
      ) : transfers.data.items.length === 0 ? (
        <StateMessage state="empty" message="No transfers are waiting for review." />
      ) : (
        <TransferTable
          transfers={transfers.data.items}
          audience="staff"
          actions={(t) =>
            rejecting === t.transferId ? (
              <div className="row" style={{ flexWrap: 'nowrap' }}>
                <label htmlFor={`reason-${t.transferId}`} className="visually-hidden">
                  Reason for rejecting {t.reference}
                </label>
                <input
                  id={`reason-${t.transferId}`}
                  placeholder="Reason"
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  style={{ minInlineSize: '12rem' }}
                  autoFocus
                />
                <button
                  type="button"
                  className="button button--danger button--small"
                  disabled={!reason.trim() || review.isPending}
                  onClick={() => void decide(t, reason.trim())}
                >
                  Reject
                </button>
                <button
                  type="button"
                  className="button button--secondary button--small"
                  onClick={() => setRejecting(null)}
                >
                  Cancel
                </button>
              </div>
            ) : (
              <div className="row" style={{ flexWrap: 'nowrap' }}>
                <button
                  type="button"
                  className="button button--success button--small"
                  disabled={review.isPending}
                  onClick={() => void decide(t)}
                >
                  Approve
                </button>
                <button
                  type="button"
                  className="button button--danger button--small"
                  onClick={() => {
                    setRejecting(t.transferId);
                    setReason('');
                  }}
                >
                  Reject
                </button>
              </div>
            )
          }
        />
      )}
    </>
  );
}
