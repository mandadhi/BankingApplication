import { formatDateTime } from '@/shared/lib/formatDateTime';
import { humanize } from '@/shared/lib/humanize';
import type { ApplicationEvent } from '../../types/customer';

/** Every step of an application, newest first. Employees' names appear for staff only. */
export function ApplicationHistory({ history }: { readonly history: readonly ApplicationEvent[] }) {
  return (
    <ol reversed>
      {[...history].reverse().map((h) => (
        <li key={`${h.occurredAtUtc}-${h.toStatus}`}>
          <strong>{humanize(h.toStatus)}</strong>{' '}
          <span className="muted small">
            {formatDateTime(h.occurredAtUtc)}
            {h.actor && ` · by ${h.actor}`}
          </span>
          {h.note && <div className="small">“{h.note}”</div>}
        </li>
      ))}
    </ol>
  );
}
