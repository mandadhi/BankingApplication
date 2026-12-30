import type { ReactNode } from 'react';
import { ResultPanel, type ResultState } from '@/shared/components/ResultPanel/ResultPanel';
import { formatMoney } from '@/shared/lib/formatMoney';
import { useLiveTransfer } from '../../hooks/useTransfers';
import { formatRate } from '../../lib/fx';
import type { Transfer, TransferStatus } from '../../types/transfer';

const OUTCOMES: Record<TransferStatus, { state: ResultState; title: string; text: string }> = {
  Completed: {
    state: 'success',
    title: 'Money sent',
    text: 'The money is in the recipient’s account.',
  },
  Processing: {
    state: 'processing',
    title: 'Money on its way',
    text: 'The other bank is accepting your transfer. This page updates on its own; you can also leave it.',
  },
  PendingReview: {
    state: 'waiting',
    title: 'Quick security check',
    text: 'Our team checks larger transfers first. No money has been taken yet. We notify you as soon as it is decided.',
  },
  Rejected: {
    state: 'failure',
    title: 'Transfer declined',
    text: 'No money was taken from your account.',
  },
  Failed: {
    state: 'failure',
    title: 'Transfer failed',
    text: 'No money was taken from your account.',
  },
  Returned: {
    state: 'failure',
    title: 'Transfer returned',
    text: 'The other bank sent the money back to your account.',
  },
};

function stepsOf(t: Transfer) {
  const checked = t.status === 'PendingReview' || t.reviewedAtUtc !== null;
  const labels = ['Received', ...(checked ? ['Security check'] : []), 'Sent', 'Arrived'];
  const done = { PendingReview: 1, Processing: labels.length - 1, Completed: labels.length };
  return t.status in done ? { labels, done: done[t.status as keyof typeof done] } : undefined;
}

/** What happened to a transfer. Follows it until it has arrived, was declined or came back. */
export function TransferResult(props: { readonly sent: Transfer; readonly actions: ReactNode }) {
  const transfer = useLiveTransfer(props.sent).data;
  const outcome = OUTCOMES[transfer.status];
  const converted =
    transfer.destinationCurrency && transfer.destinationCurrency !== transfer.currency;

  return (
    <ResultPanel
      state={outcome.state}
      title={outcome.title}
      amount={formatMoney(transfer.amount, transfer.currency)}
      steps={stepsOf(transfer)}
      actions={props.actions}
    >
      <p className="muted">
        to {transfer.beneficiaryName ?? 'the recipient'}
        {transfer.type === 'Interbank' ? ` at ${transfer.bankName ?? transfer.bankCode}` : ''} · ref{' '}
        <span className="mono">{transfer.reference}</span>
      </p>
      {converted && (
        <p className="muted">
          They get{' '}
          <strong>
            {formatMoney(transfer.destinationAmount ?? 0, transfer.destinationCurrency)}
          </strong>{' '}
          at 1 {transfer.currency} = {formatRate(transfer.exchangeRate ?? 0)}{' '}
          {transfer.destinationCurrency}
        </p>
      )}
      {outcome.state === 'failure' && transfer.failureReason && <p>{transfer.failureReason}</p>}
      <p>{outcome.text}</p>
    </ResultPanel>
  );
}
