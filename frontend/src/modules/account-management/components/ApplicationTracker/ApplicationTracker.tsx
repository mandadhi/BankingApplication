import { cx } from '@/shared/lib/classNames';
import { formatDate } from '@/shared/lib/formatDate';
import type { AccountStatus } from '../../types/account';
import styles from './ApplicationTracker.module.css';

interface ApplicationTrackerProps {
  readonly status: AccountStatus;
  readonly submittedAtUtc: string;
  readonly decidedAtUtc: string | null;
}

/**
 * Customer-facing progress of an account application: Submitted → Under review → Approved or Declined.
 * Uses plain language, not the bank's internal statuses.
 */
export function ApplicationTracker({
  status,
  submittedAtUtc,
  decidedAtUtc,
}: ApplicationTrackerProps) {
  const declined = status === 'Rejected';
  const decided = status !== 'PendingApproval';
  const steps = [
    { label: 'Submitted', detail: formatDate(submittedAtUtc), state: 'done' },
    {
      label: 'Under review',
      detail: decided ? 'Completed' : 'In progress',
      state: decided ? 'done' : 'current',
    },
    {
      label: declined ? 'Declined' : 'Approved',
      detail: decided ? (decidedAtUtc ? formatDate(decidedAtUtc) : '') : 'Waiting',
      state: decided ? (declined ? 'declined' : 'done') : 'todo',
    },
  ] as const;

  return (
    <ol className={styles.tracker}>
      {steps.map((step) => (
        <li key={step.label} className={cx(styles.step, styles[step.state])}>
          <span className={styles.dot} aria-hidden="true">
            {step.state === 'done' ? '✓' : step.state === 'declined' ? '✕' : ''}
          </span>
          <span className={styles.label}>{step.label}</span>
          <span className={styles.detail}>{step.detail}</span>
        </li>
      ))}
    </ol>
  );
}
