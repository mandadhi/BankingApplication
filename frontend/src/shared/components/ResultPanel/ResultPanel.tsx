import type { ReactNode } from 'react';
import { cx } from '../../lib/classNames';
import styles from './ResultPanel.module.css';

export type ResultState = 'processing' | 'success' | 'waiting' | 'failure';

const ICONS: Record<ResultState, string> = {
  processing: '',
  success: '✓',
  waiting: '⏳',
  failure: '✕',
};

interface ResultPanelProps {
  readonly state: ResultState;
  readonly title: string;
  readonly amount?: string;
  /** Where the work is: finished steps, the current one, and what is left. */
  readonly steps?: { readonly labels: readonly string[]; readonly done: number };
  readonly children?: ReactNode;
  readonly actions?: ReactNode;
}

/** The outcome of something important, on its own: working on it, done, waiting for someone, or failed. */
export function ResultPanel({ state, title, amount, steps, children, actions }: ResultPanelProps) {
  return (
    <section className={cx('card', styles.panel)} data-state={state}>
      <div className={styles.outcome} role={state === 'failure' ? 'alert' : 'status'}>
        <span className={cx(styles.icon, styles[state])} aria-hidden="true">
          {ICONS[state]}
        </span>
        <h2 className={styles.title}>{title}</h2>
        {amount && <p className={styles.amount}>{amount}</p>}
        {children}
      </div>
      {steps && (
        <ol className={styles.steps} aria-label="Progress">
          {steps.labels.map((label, index) => (
            <li
              key={label}
              className={cx(
                index < steps.done && styles.done,
                index === steps.done && styles.current,
              )}
              aria-current={index === steps.done ? 'step' : undefined}
            >
              {label}
              {index < steps.done && <span className="visually-hidden"> (done)</span>}
            </li>
          ))}
        </ol>
      )}
      {actions && (
        <div className="row" style={{ justifyContent: 'center' }}>
          {actions}
        </div>
      )}
    </section>
  );
}
