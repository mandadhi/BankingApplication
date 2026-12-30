import { useState } from 'react';
import { cx } from '@/shared/lib/classNames';
import { formatMoney } from '@/shared/lib/formatMoney';
import { bucketLabel, bucketStarts } from '../../lib/periods';
import type { FlowBucket, FlowPeriod } from '../../types/transaction';
import styles from './FlowChart.module.css';

const SERIES = [
  { key: 'credited', label: 'Credited' },
  { key: 'debited', label: 'Debited' },
] as const;

interface FlowChartProps {
  readonly period: FlowPeriod;
  /** Any day of the period. */
  readonly day: string;
  readonly currency: string;
  /** Buckets without movements are missing and drawn as gaps. */
  readonly buckets: readonly FlowBucket[];
}

/** Credited next to debited per day or month, in one currency. Hover or focus a bucket to read it. */
export function FlowChart({ period, day, currency, buckets }: FlowChartProps) {
  const [active, setActive] = useState<string | null>(null);
  const byStart = new Map(buckets.filter((b) => b.currency === currency).map((b) => [b.start, b]));
  const starts = bucketStarts(period, day);
  const max = Math.max(0, ...[...byStart.values()].flatMap((b) => [b.credited, b.debited]));
  const describe = (start: string) => {
    const b = byStart.get(start);
    return b
      ? `${bucketLabel(period, start)}: credited ${formatMoney(b.credited, currency)}, debited ${formatMoney(b.debited, currency)}`
      : `${bucketLabel(period, start)}: nothing`;
  };
  const labels = period === 'Month' ? [starts[0], starts[starts.length - 1]] : starts;
  const unit = period === 'Month' ? 'Day' : 'Month';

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
        {starts.map((start) => {
          const b = byStart.get(start);
          return (
            <button
              key={start}
              type="button"
              className={styles.bucket}
              aria-label={describe(start)}
              tabIndex={b ? 0 : -1}
              onMouseEnter={() => setActive(start)}
              onFocus={() => setActive(start)}
            >
              {b &&
                SERIES.map((s) => (
                  <span
                    key={s.key}
                    className={styles.bar}
                    style={{
                      blockSize: `${(b[s.key] / max) * 85}%`,
                      minBlockSize: b[s.key] > 0 ? 1 : 0,
                      background: `var(--${s.key})`,
                    }}
                  />
                ))}
            </button>
          );
        })}
      </div>
      <div className={cx(styles.axis, period === 'Month' && styles.ends)} aria-hidden="true">
        {labels.map((start) => (
          <span key={start}>{bucketLabel(period, start)}</span>
        ))}
      </div>
      <p className={styles.readout} aria-hidden="true">
        {active ? (
          describe(active)
        ) : (
          <span className="muted">Point at a {unit.toLowerCase()} to see its amounts.</span>
        )}
      </p>
      <details>
        <summary className="small">Show as a table</summary>
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">
              Credited and debited per {unit.toLowerCase()} in {currency}
            </caption>
            <thead>
              <tr>
                <th scope="col">{unit}</th>
                {SERIES.map((s) => (
                  <th key={s.key} scope="col">
                    {s.label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {[...byStart.values()].map((b) => (
                <tr key={b.start}>
                  <th scope="row">{bucketLabel(period, b.start)}</th>
                  {SERIES.map((s) => (
                    <td key={s.key} className="amount">
                      {formatMoney(b[s.key], currency)}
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
