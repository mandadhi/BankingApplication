import { cx } from '../../lib/classNames';
import styles from './ProgressBar.module.css';

interface ProgressBarProps {
  readonly value: number;
  readonly max: number;
  /** Accessible name, e.g. "New accounts". */
  readonly label: string;
}

/** Horizontal progress toward a target. Over 100% is shown as complete; colour is never the only signal. */
export function ProgressBar({ value, max, label }: ProgressBarProps) {
  const percent = max > 0 ? Math.round((value / max) * 100) : 0;
  const width = Math.min(100, percent);
  const tone =
    max <= 0
      ? styles.none
      : percent >= 100
        ? styles.done
        : percent >= 60
          ? styles.good
          : styles.low;
  return (
    <div className={styles.wrap}>
      <div
        className={styles.track}
        role="progressbar"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={max > 0 ? max : 100}
        aria-valuenow={max > 0 ? Math.min(value, max) : 0}
        aria-valuetext={max > 0 ? `${value} of ${max} (${percent}%)` : `${value}, no target set`}
      >
        <span className={cx(styles.fill, tone)} style={{ inlineSize: `${width}%` }} />
      </div>
      <span className={styles.caption}>
        {value} / {max > 0 ? max : '—'}{' '}
        {max > 0 && <span className={styles.percent}>{percent}%</span>}
      </span>
    </div>
  );
}
