import { humanize } from '@/shared/lib/humanize';
import { ACCOUNT_STATUSES, type AccountStatus } from '../../types/account';
import styles from './StatusFilter.module.css';

interface StatusFilterProps {
  readonly selected: AccountStatus | null;
  readonly onChange: (status: AccountStatus | null) => void;
}

/** Status filter rendered as an accessible segmented control. */
export function StatusFilter({ selected, onChange }: StatusFilterProps) {
  return (
    <div className={styles.filter} role="group" aria-label="Filter by status">
      <button
        type="button"
        className={styles.option}
        aria-pressed={selected === null}
        onClick={() => onChange(null)}
      >
        All
      </button>
      {ACCOUNT_STATUSES.map((status) => (
        <button
          key={status}
          type="button"
          className={styles.option}
          aria-pressed={selected === status}
          onClick={() => onChange(status)}
        >
          {humanize(status)}
        </button>
      ))}
    </div>
  );
}
