import { useNotifications } from '@/core/notifications';
import { cx } from '@/shared/lib/classNames';
import styles from './Toasts.module.css';

/** Accessible live region for transient notifications. */
export function Toasts() {
  const { items, dismiss } = useNotifications();
  return (
    <section className={styles.toasts} aria-live="polite" aria-label="Notifications">
      {items.map((n) => (
        <div
          key={n.id}
          className={cx(styles.toast, n.kind !== 'info' && styles[n.kind])}
          role="status"
        >
          <span>{n.message}</span>
          <button
            type="button"
            className={styles.close}
            onClick={() => dismiss(n.id)}
            aria-label="Dismiss notification"
          >
            ×
          </button>
        </div>
      ))}
    </section>
  );
}
