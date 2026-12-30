import { useState, type FormEvent, type ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { humanize } from '@/shared/lib/humanize';
import { useReverseTransaction, useTransaction } from '../../hooks/useTransactions';
import { partiesOf, TRANSACTION_TONES, TYPE_LABELS } from '../../lib/transactions';
import type { TransactionDetails } from '../../types/transaction';
import styles from '../page.module.css';

/** One transaction: what happened, its reversal and, for staff who may see them, ledger entries and audit trail. */
export function TransactionDetailsPage() {
  const { transactionId = '' } = useParams();
  const details = useTransaction(transactionId);

  if (details.isPending) {
    return <StateMessage state="loading" message="Loading transaction…" />;
  }
  if (details.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(details.error, 'The transaction could not be loaded.')}
        onRetry={() => void details.refetch()}
      />
    );
  }
  return <Details key={transactionId} details={details.data} />;
}

function Details({ details }: { readonly details: TransactionDetails }) {
  const { transaction: t, reversal, ledgerEntries, auditTrail } = details;
  const { from, to } = partiesOf(t);
  const isReversal = reversal?.reversalTransactionId === t.transactionId;

  return (
    <>
      <PageHeader
        heading={TYPE_LABELS[t.type]}
        description={t.reference}
        actions={<StatusBadge label={t.status} tone={TRANSACTION_TONES[t.status]} />}
      />
      <div className={styles.page}>
        <section className="card" aria-label="Details">
          <dl className="form-grid" style={{ margin: 0 }}>
            <Fact label="Amount">{formatMoney(t.amount, t.currency)}</Fact>
            {t.destinationCurrency !== t.currency && (
              <Fact label="Received">
                {formatMoney(t.destinationAmount, t.destinationCurrency)}
              </Fact>
            )}
            <Fact label="From">{from}</Fact>
            <Fact label="To">{to}</Fact>
            <Fact label="Started">{formatDateTime(t.initiatedAtUtc)}</Fact>
            {t.completedAtUtc && <Fact label="Finished">{formatDateTime(t.completedAtUtc)}</Fact>}
            <Fact label="Channel">{humanize(t.channel)}</Fact>
            {t.initiatedBy && <Fact label="Made by">{t.initiatedBy}</Fact>}
            {t.description && <Fact label="Description">{t.description}</Fact>}
          </dl>
          {t.failureReason && (
            <p className="form-error" style={{ marginBlockStart: 'var(--space-4)' }}>
              No money was moved. {t.failureReason}
            </p>
          )}
        </section>

        {reversal && (
          <section className="card" aria-labelledby="reversal-heading">
            <h2 id="reversal-heading" className="section-title">
              {isReversal ? 'This reverses another transaction' : 'This transaction was reversed'}
            </h2>
            <p style={{ margin: 0 }}>
              {isReversal ? 'Original: ' : 'Reversal: '}
              <Link
                className="mono"
                to={`/transactions/${isReversal ? reversal.originalTransactionId : reversal.reversalTransactionId}`}
              >
                {isReversal ? reversal.originalReference : reversal.reversalReference}
              </Link>
            </p>
            <p style={{ marginBlockEnd: 0 }}>
              Reason: {reversal.reason}
              <span className="muted small">
                {' '}
                · {formatDateTime(reversal.reversedAtUtc)}
                {reversal.reversedBy && ` by ${reversal.reversedBy}`}
              </span>
            </p>
          </section>
        )}

        {details.canReverse && <ReverseForm transactionId={t.transactionId} />}

        {ledgerEntries && ledgerEntries.length > 0 && (
          <section aria-labelledby="ledger-heading">
            <h2 id="ledger-heading" className="section-title">
              Ledger entries
            </h2>
            <div className="table-wrap">
              <table className="table">
                <caption className="visually-hidden">Ledger entries</caption>
                <thead>
                  <tr>
                    <th scope="col">Account</th>
                    <th scope="col">Debit</th>
                    <th scope="col">Credit</th>
                    <th scope="col">Balance after</th>
                    <th scope="col">Posted</th>
                  </tr>
                </thead>
                <tbody>
                  {ledgerEntries.map((e) => (
                    <tr key={e.entryId}>
                      <td>
                        <span className="mono">{e.account}</span>
                        <div className="muted small">{e.description}</div>
                      </td>
                      <td className="amount">
                        {e.direction === 'Debit' && formatMoney(e.amount, e.currency)}
                      </td>
                      <td className="amount">
                        {e.direction === 'Credit' && formatMoney(e.amount, e.currency)}
                      </td>
                      <td className="amount">
                        {e.balanceAfter === null ? '—' : formatMoney(e.balanceAfter, e.currency)}
                      </td>
                      <td>{formatDateTime(e.postedAtUtc)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        )}

        {auditTrail && auditTrail.length > 0 && (
          <section className="card" aria-labelledby="audit-heading">
            <h2 id="audit-heading" className="section-title">
              Audit trail
            </h2>
            <ul className="stack" style={{ margin: 0, paddingInlineStart: 'var(--space-4)' }}>
              {auditTrail.map((a) => (
                <li key={`${a.action}-${a.occurredAtUtc}`}>
                  {humanize(a.action)} by {a.actor}, {formatDateTime(a.occurredAtUtc)}
                  {a.details && <div className="muted small">{a.details}</div>}
                </li>
              ))}
            </ul>
          </section>
        )}
      </div>
    </>
  );
}

function ReverseForm({ transactionId }: { readonly transactionId: string }) {
  const reverse = useReverseTransaction(transactionId);
  const [reason, setReason] = useState('');
  const [confirmed, setConfirmed] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    try {
      const reversal = await reverse.mutateAsync(reason.trim());
      notifications.success(`Reversed. New reference: ${reversal.reference}.`);
    } catch {
      // Shown below.
    }
  }

  return (
    <form className="card stack" aria-labelledby="reverse-heading" onSubmit={(e) => void submit(e)}>
      <h2 id="reverse-heading" className="section-title">
        Reverse this transaction
      </h2>
      <div className="field">
        <label htmlFor="reverse-reason">Reason</label>
        <input
          id="reverse-reason"
          maxLength={300}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </div>
      <label className="row">
        <input
          type="checkbox"
          style={{ inlineSize: 'auto' }}
          checked={confirmed}
          onChange={(e) => setConfirmed(e.target.checked)}
        />
        Move the money back. This cannot be undone.
      </label>
      {reverse.isError && (
        <p className="form-error" role="alert">
          {errorDetail(reverse.error, 'The transaction could not be reversed.')}
        </p>
      )}
      <div className="form-actions">
        <button
          type="submit"
          className="button button--danger"
          disabled={!reason.trim() || !confirmed || reverse.isPending}
        >
          {reverse.isPending ? 'Reversing…' : 'Reverse transaction'}
        </button>
      </div>
    </form>
  );
}

function Fact({ label, children }: { readonly label: string; readonly children: ReactNode }) {
  return (
    <div>
      <dt className="muted small">{label}</dt>
      <dd style={{ margin: 0 }}>{children}</dd>
    </div>
  );
}
