import { Link } from 'react-router';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { partiesOf, TRANSACTION_TONES, TYPE_LABELS } from '../../lib/transactions';
import type { Transaction, TransactionSort } from '../../types/transaction';

interface TransactionTableProps {
  readonly transactions: readonly Transaction[];
  readonly caption: string;
  /** The viewed customer's accounts. Says whether each transaction credited or debited them. */
  readonly ownAccountIds?: ReadonlySet<string>;
  /** Makes the date, reference and amount columns sortable. */
  readonly sorting?: {
    readonly sort: TransactionSort;
    readonly descending: boolean;
    readonly onSort: (sort: TransactionSort) => void;
  };
}

export function TransactionTable({
  transactions,
  caption,
  ownAccountIds,
  sorting,
}: TransactionTableProps) {
  const column = (label: string, sort: TransactionSort) => {
    const active = sorting?.sort === sort;
    return (
      <th
        scope="col"
        aria-sort={active ? (sorting.descending ? 'descending' : 'ascending') : undefined}
      >
        {sorting ? (
          <button
            type="button"
            className="button button--secondary button--small"
            onClick={() => sorting.onSort(sort)}
          >
            {label}
            <span aria-hidden="true">{active ? (sorting.descending ? '↓' : '↑') : '↕'}</span>
          </button>
        ) : (
          label
        )}
      </th>
    );
  };

  return (
    <div className="table-wrap">
      <table className="table">
        <caption className="visually-hidden">{caption}</caption>
        <thead>
          <tr>
            {column('Date', 'Date')}
            {column('Reference', 'Reference')}
            <th scope="col">Type</th>
            {ownAccountIds ? (
              <th scope="col">From / to</th>
            ) : (
              <>
                <th scope="col">From</th>
                <th scope="col">To</th>
              </>
            )}
            {column('Amount', 'Amount')}
            <th scope="col">Status</th>
          </tr>
        </thead>
        <tbody>
          {transactions.map((t) => {
            const { from, to } = partiesOf(t);
            return (
              <tr key={t.transactionId}>
                <td>{formatDateTime(t.initiatedAtUtc)}</td>
                <td className="mono">
                  <Link to={`/transactions/${t.transactionId}`}>{t.reference}</Link>
                </td>
                <td>
                  {TYPE_LABELS[t.type]}
                  {t.description && <div className="muted small">{t.description}</div>}
                </td>
                {ownAccountIds ? (
                  <td className="mono">
                    <div>{from}</div>
                    <div>→ {to}</div>
                  </td>
                ) : (
                  <>
                    <td className="mono">{from}</td>
                    <td className="mono">{to}</td>
                  </>
                )}
                <td className="amount">
                  {amountOf(t, ownAccountIds)}
                  {ownAccountIds && <div className="small">{directionOf(t, ownAccountIds)}</div>}
                </td>
                <td>
                  <StatusBadge label={t.status} tone={TRANSACTION_TONES[t.status]} />
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

/** Refused transactions moved nothing, and an opening balance is not a movement (the totals leave it out). */
function directionOf(
  t: Transaction,
  own: ReadonlySet<string>,
): 'Credited' | 'Debited' | 'Between own accounts' | null {
  const out = t.sourceAccountId !== null && own.has(t.sourceAccountId);
  const into = t.destinationAccountId !== null && own.has(t.destinationAccountId);
  if (
    t.status === 'Failed' ||
    t.status === 'Initiated' ||
    t.type === 'OpeningBalance' ||
    (!out && !into)
  ) {
    return null;
  }
  return out && into ? 'Between own accounts' : out ? 'Debited' : 'Credited';
}

/** What arrived, in the receiving account's currency, when the transaction only credited the viewed accounts. */
function amountOf(t: Transaction, own?: ReadonlySet<string>): string {
  return own && directionOf(t, own) === 'Credited'
    ? formatMoney(t.destinationAmount, t.destinationCurrency)
    : formatMoney(t.amount, t.currency);
}
