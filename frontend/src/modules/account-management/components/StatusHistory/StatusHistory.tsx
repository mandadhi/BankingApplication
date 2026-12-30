import { formatDateTime } from '@/shared/lib/formatDateTime';
import { humanize } from '@/shared/lib/humanize';
import type { AccountStatusChange } from '../../types/account';
import styles from './StatusHistory.module.css';

/** Staff timeline of an account's lifecycle changes. */
export function StatusHistory({ history }: { readonly history: readonly AccountStatusChange[] }) {
  return (
    <ol className={styles.timeline}>
      {[...history].reverse().map((change) => (
        <li key={`${change.toStatus}-${change.changedAtUtc}`}>
          <strong>{humanize(change.toStatus)}</strong>
          <span className="muted small">
            {formatDateTime(change.changedAtUtc)} · by {change.changedBy}
          </span>
          {change.reason && <span className="small">“{change.reason}”</span>}
        </li>
      ))}
    </ol>
  );
}
