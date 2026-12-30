import { useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { useFxRates, useSetFxRate } from '../../hooks/useFx';
import { crossRate, formatRate } from '../../lib/fx';
import type { FxRate } from '../../types/transfer';
import styles from './ExchangeRatesPanel.module.css';

/**
 * Administrator: the bank's exchange rates against the base currency, and what every pair works out to with the
 * current margin. The margin and the on/off switch are bank settings (Foreign exchange).
 */
export function ExchangeRatesPanel({ canEdit }: { readonly canEdit: boolean }) {
  const rates = useFxRates();

  if (rates.isPending) {
    return <StateMessage state="loading" message="Loading exchange rates…" />;
  }
  if (rates.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(rates.error, 'Exchange rates could not be loaded.')}
        onRetry={() => void rates.refetch()}
      />
    );
  }

  const { baseCurrency, spreadPercent, enabled } = rates.data;
  const all = rates.data.rates;

  return (
    <div className="stack">
      <p className="muted">
        1 {baseCurrency} buys the amounts below. Cross-currency transfers are{' '}
        <strong>{enabled ? 'on' : 'off'}</strong> and customers pay a margin of{' '}
        <strong>{spreadPercent}%</strong>; change both under Foreign exchange in the settings.
      </p>
      <div className="table-wrap">
        <table className="table">
          <caption className="visually-hidden">Exchange rates against {baseCurrency}</caption>
          <thead>
            <tr>
              <th scope="col">Currency</th>
              <th scope="col">Units per 1 {baseCurrency}</th>
              <th scope="col">Last changed</th>
            </tr>
          </thead>
          <tbody>
            {all.map((rate) => (
              <RateRow key={rate.currency} rate={rate} base={baseCurrency} canEdit={canEdit} />
            ))}
          </tbody>
        </table>
      </div>

      <h3 className="section-title">What customers get, per pair</h3>
      <div className="table-wrap">
        <table className={`table ${styles.matrix}`}>
          <caption className="visually-hidden">
            Rate customers get when sending from the row currency to the column currency, including
            the margin
          </caption>
          <thead>
            <tr>
              <th scope="col">1 unit of</th>
              {all.map((to) => (
                <th key={to.currency} scope="col">
                  → {to.currency}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {all.map((from) => (
              <tr key={from.currency}>
                <th scope="row">{from.currency}</th>
                {all.map((to) => (
                  <td key={to.currency} className="amount">
                    {from.currency === to.currency
                      ? '1'
                      : formatRate(crossRate(from.unitsPerBase, to.unitsPerBase, spreadPercent))}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

function RateRow({
  rate,
  base,
  canEdit,
}: {
  readonly rate: FxRate;
  readonly base: string;
  readonly canEdit: boolean;
}) {
  const save = useSetFxRate();
  const [value, setValue] = useState(String(rate.unitsPerBase));
  const [error, setError] = useState<string | null>(null);
  const isBase = rate.currency === base;
  const parsed = Number(value);
  const valid = value.trim() !== '' && Number.isFinite(parsed) && parsed > 0;
  const changed = valid && parsed !== rate.unitsPerBase;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    try {
      await save.mutateAsync({ currency: rate.currency, unitsPerBase: parsed });
      notifications.success(`${rate.currency} rate saved.`);
    } catch (e) {
      setError(errorDetail(e, 'The rate could not be saved.'));
    }
  }

  return (
    <tr>
      <th scope="row">{rate.currency}</th>
      <td>
        {canEdit && !isBase ? (
          <form className={styles.rateForm} onSubmit={(e) => void submit(e)} noValidate>
            <label htmlFor={`rate-${rate.currency}`} className="visually-hidden">
              {rate.currency} per 1 {base}
            </label>
            <input
              id={`rate-${rate.currency}`}
              inputMode="decimal"
              value={value}
              onChange={(e) => setValue(e.target.value.replace(/[^\d.]/g, ''))}
              aria-invalid={!valid || error ? true : undefined}
              aria-describedby={error ? `rate-${rate.currency}-error` : undefined}
            />
            <button
              type="submit"
              className="button button--small"
              disabled={!changed || save.isPending}
            >
              {save.isPending ? 'Saving…' : 'Save'}
            </button>
            {error && (
              <span id={`rate-${rate.currency}-error`} className={styles.error} role="alert">
                {error}
              </span>
            )}
          </form>
        ) : (
          <span className="amount">{rate.unitsPerBase}</span>
        )}
        {isBase && <span className="muted small"> (base currency)</span>}
      </td>
      <td className="muted small">
        {rate.updatedAtUtc
          ? `${formatDateTime(rate.updatedAtUtc)} · ${rate.updatedBy ?? ''}`
          : 'Not changed yet'}
      </td>
    </tr>
  );
}
