import { useState } from 'react';
import { formatMoney } from '@/shared/lib/formatMoney';
import type { DailySummary } from '../../types/transaction';
import styles from './VolumeChart.module.css';

const SERIES = [
  { key: 'deposits', label: 'Deposits' },
  { key: 'withdrawals', label: 'Withdrawals' },
  { key: 'transfers', label: 'Transfers' },
] as const;

const dayLabel = new Intl.DateTimeFormat(undefined, {
  month: 'short',
  day: 'numeric',
  timeZone: 'UTC',
});
const label = (day: string) => dayLabel.format(new Date(`${day}T00:00:00Z`));

interface VolumeChartProps {
  readonly from: string;
  readonly to: string;
  readonly currency: string;
  /** Days without transactions are missing and drawn as gaps. */
  readonly days: readonly DailySummary[];
}

/** Completed volume per UTC day in one currency, stacked by kind. Hover or focus a day to read it. */
export function VolumeChart({ from, to, currency, days }: VolumeChartProps) {
  const [active, setActive] = useState<string | null>(null);
  const byDate = new Map(days.filter((d) => d.currency === currency).map((d) => [d.date, d]));
  const all: string[] = [];
  for (let t = Date.parse(from); t <= Date.parse(to); t += 86_400_000) {
    all.push(new Date(t).toISOString().slice(0, 10));
  }
  const total = (d: DailySummary) => d.deposits + d.withdrawals + d.transfers;
  const max = Math.max(0, ...[...byDate.values()].map(total));
  const describe = (day: string) => {
    const d = byDate.get(day);
    return d
      ? `${label(day)}: ${SERIES.filter((s) => d[s.key] > 0)
          .map((s) => `${s.label.toLowerCase()} ${formatMoney(d[s.key], currency)}`)
          .join(', ')}`
      : `${label(day)}: nothing`;
  };

  return (
    <div className={styles.chart}>
      <ul className={styles.legend} aria-label="Legend">
        {SERIES.map((s) => (
          <li key={s.key}>
            <span className={styles.key} style={{ background: `var(--${s.key})` }} />
            {s.label}
          </li>
        ))}
      </ul>
      <div className={styles.plot} onMouseLeave={() => setActive(null)}>
        {max > 0 && <span className={styles.top}>{formatMoney(max, currency)}</span>}
        {all.map((day) => {
          const d = byDate.get(day);
          return (
            <button
              key={day}
              type="button"
              className={styles.day}
              aria-label={describe(day)}
              tabIndex={d ? 0 : -1}
              onMouseEnter={() => setActive(day)}
              onFocus={() => setActive(day)}
            >
              {d &&
                [...SERIES]
                  .reverse()
                  .filter((s) => d[s.key] > 0)
                  .map((s) => (
                    <span
                      key={s.key}
                      className={styles.segment}
                      style={{
                        blockSize: `${(d[s.key] / max) * 85}%`,
                        background: `var(--${s.key})`,
                      }}
                    />
                  ))}
            </button>
          );
        })}
      </div>
      <div className={styles.axis} aria-hidden="true">
        <span>{label(from)}</span>
        <span>{label(to)}</span>
      </div>
      <p className={styles.readout} aria-hidden="true">
        {active ? (
          describe(active)
        ) : (
          <span className="muted">Point at a day to see its amounts.</span>
        )}
      </p>
      <details>
        <summary className="small">Show as a table</summary>
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Volume per day in {currency}</caption>
            <thead>
              <tr>
                <th scope="col">Day</th>
                {SERIES.map((s) => (
                  <th key={s.key} scope="col">
                    {s.label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {[...byDate.values()].map((d) => (
                <tr key={d.date}>
                  <th scope="row">{label(d.date)}</th>
                  {SERIES.map((s) => (
                    <td key={s.key} className="amount">
                      {formatMoney(d[s.key], currency)}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  );
}
