import { useState, type FormEvent } from 'react';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatMoney } from '@/shared/lib/formatMoney';
import { TransactionTabs } from '../../components/Tabs/Tabs';
import { useChangeLimit, useTransactionLimits } from '../../hooks/useTransactions';
import { parseAmount } from '../../lib/transactions';
import { TransactionPermissions as P, type TransactionLimit } from '../../types/transaction';

/** What one account can move, per transaction and per day. The administrator can change it. */
export function TransactionLimitsPage() {
  const canEdit = usePermissions().has(P.manageLimits);
  const limits = useTransactionLimits();
  const [editing, setEditing] = useState<string | null>(null);

  return (
    <>
      <PageHeader
        heading="Transaction limits"
        description={
          canEdit
            ? 'For one account. Changes apply straight away and are recorded.'
            : 'For one account. Days are counted in UTC.'
        }
      />
      <TransactionTabs />
      {limits.isPending ? (
        <StateMessage state="loading" message="Loading limits…" />
      ) : limits.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(limits.error, 'Limits could not be loaded.')}
          onRetry={() => void limits.refetch()}
        />
      ) : (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Transaction limits</caption>
            <thead>
              <tr>
                <th scope="col">Type</th>
                <th scope="col">Currency</th>
                <th scope="col">Per transaction</th>
                <th scope="col">Per day</th>
                {canEdit && (
                  <th scope="col">
                    <span className="visually-hidden">Actions</span>
                  </th>
                )}
              </tr>
            </thead>
            <tbody>
              {limits.data.map((l) => {
                const id = `${l.type}-${l.currency}`;
                return editing === id ? (
                  <EditRow key={id} limit={l} onClose={() => setEditing(null)} />
                ) : (
                  <tr key={id}>
                    <td>{l.type}</td>
                    <td>{l.currency}</td>
                    <td className="amount">{formatMoney(l.perTransaction, l.currency)}</td>
                    <td className="amount">{formatMoney(l.daily, l.currency)}</td>
                    {canEdit && (
                      <td>
                        <button
                          type="button"
                          className="button button--secondary button--small"
                          aria-label={`Change ${l.type} ${l.currency}`}
                          onClick={() => setEditing(id)}
                        >
                          Change
                        </button>
                      </td>
                    )}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}

function EditRow({
  limit,
  onClose,
}: {
  readonly limit: TransactionLimit;
  readonly onClose: () => void;
}) {
  const change = useChangeLimit();
  const [single, setSingle] = useState(String(limit.perTransaction));
  const [daily, setDaily] = useState(String(limit.daily));
  const [perTransaction, perDay] = [parseAmount(single), parseAmount(daily)];
  const valid = perTransaction !== null && perDay !== null && perTransaction <= perDay;
  const formId = `limit-${limit.type}-${limit.currency}`;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!valid) {
      return;
    }
    try {
      await change.mutateAsync({
        type: limit.type,
        currency: limit.currency,
        perTransaction,
        daily: perDay,
      });
      notifications.success(`${limit.type} limit for ${limit.currency} changed.`);
      onClose();
    } catch {
      // Shown below.
    }
  }

  return (
    <tr>
      <td>{limit.type}</td>
      <td>{limit.currency}</td>
      <td>
        <input
          form={formId}
          aria-label="Per transaction"
          inputMode="decimal"
          value={single}
          onChange={(e) => setSingle(e.target.value)}
        />
      </td>
      <td>
        <input
          form={formId}
          aria-label="Per day"
          inputMode="decimal"
          value={daily}
          onChange={(e) => setDaily(e.target.value)}
        />
      </td>
      <td>
        <form id={formId} className="row" onSubmit={(e) => void submit(e)}>
          <button
            type="submit"
            className="button button--small"
            disabled={!valid || change.isPending}
          >
            Save
          </button>
          <button
            type="button"
            className="button button--secondary button--small"
            onClick={onClose}
          >
            Cancel
          </button>
        </form>
        {(!valid || change.isError) && (
          <span className="small" role="alert" style={{ color: 'var(--color-danger)' }}>
            {valid
              ? errorDetail(change.error, 'The limit could not be changed.')
              : 'Enter two amounts; the daily one cannot be smaller.'}
          </span>
        )}
      </td>
    </tr>
  );
}
