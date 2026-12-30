import type { ReactNode } from 'react';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { humanize } from '@/shared/lib/humanize';
import { formatRate } from '../../lib/fx';
import { CUSTOMER_TRANSFER_LABELS, recipientOf, TRANSFER_STATUS_TONES } from '../../lib/status';
import type { Transfer } from '../../types/transfer';

interface TransferTableProps {
  readonly transfers: readonly Transfer[];
  /** Customers see plain-language statuses; staff see the operational ones plus who initiated. */
  readonly audience: 'customer' | 'staff';
  readonly actions?: (transfer: Transfer) => ReactNode;
}

/** Transfers with amount, counterparty and status. */
export function TransferTable({ transfers, audience, actions }: TransferTableProps) {
  return (
    <div className="table-wrap">
      <table className="table">
        <caption className="visually-hidden">Transfers</caption>
        <thead>
          <tr>
            <th scope="col">Date</th>
            <th scope="col">To</th>
            <th scope="col">From</th>
            <th scope="col">Amount</th>
            <th scope="col">Status</th>
            {audience === 'staff' && <th scope="col">Initiated by</th>}
            {actions && (
              <th scope="col">
                <span className="visually-hidden">Actions</span>
              </th>
            )}
          </tr>
        </thead>
        <tbody>
          {transfers.map((t) => (
            <tr key={t.transferId}>
              <td>
                {formatDateTime(t.initiatedAtUtc)}
                <div className="muted small mono">{t.reference}</div>
              </td>
              <td>
                {recipientOf(t)}
                <div className="muted small">
                  {t.type === 'Interbank' ? 'Other bank' : 'Within the bank'}
                  {t.remarks ? ` · ${t.remarks}` : ''}
                </div>
              </td>
              <td className="mono">{t.sourceAccountMasked}</td>
              <td className="amount">
                {formatMoney(t.amount, t.currency)}
                {t.destinationCurrency && t.destinationCurrency !== t.currency && (
                  <div className="muted small">
                    → {formatMoney(t.destinationAmount ?? 0, t.destinationCurrency)} at{' '}
                    {formatRate(t.exchangeRate ?? 0)}
                  </div>
                )}
              </td>
              <td>
                <StatusBadge
                  label={
                    audience === 'customer'
                      ? CUSTOMER_TRANSFER_LABELS[t.status]
                      : humanize(t.status)
                  }
                  tone={TRANSFER_STATUS_TONES[t.status]}
                />
                {t.failureReason && <div className="muted small">{t.failureReason}</div>}
              </td>
              {audience === 'staff' && (
                <td>
                  {t.initiatedBy}
                  <div className="muted small">{t.branchCode}</div>
                </td>
              )}
              {actions && <td>{actions(t)}</td>}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
