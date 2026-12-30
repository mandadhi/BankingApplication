import type { ReactNode } from 'react';
import { cx } from '../../lib/classNames';
import styles from './KpiTile.module.css';

interface KpiTileProps {
  readonly label: string;
  readonly value: ReactNode;
  readonly hint?: ReactNode;
  readonly icon?: string;
  readonly tone?: 'primary' | 'success' | 'warning' | 'danger' | 'neutral';
}

/** A headline number with its label and an optional supporting line. */
export function KpiTile({ label, value, hint, icon, tone = 'neutral' }: KpiTileProps) {
  return (
    <div className={cx(styles.tile, styles[tone])}>
      <div className={styles.top}>
        <span className={styles.label}>{label}</span>
        {icon && (
          <span className={styles.icon} aria-hidden="true">
            {icon}
          </span>
        )}
      </div>
      <span className={styles.value}>{value}</span>
      {hint && <span className={styles.hint}>{hint}</span>}
    </div>
  );
}
