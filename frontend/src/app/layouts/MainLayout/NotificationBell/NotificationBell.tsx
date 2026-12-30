import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { useNotificationHistory, type Notification } from '@/core/notifications';
import { describeNotification, useMyNotifications } from '@/modules/customer-management';
import { cx } from '@/shared/lib/classNames';
import { relativeTime } from '@/shared/lib/formatDateTime';
import styles from './NotificationBell.module.css';

const KIND_LABELS: Record<Notification['kind'], string> = {
  error: 'Problem',
  success: 'Done',
  info: 'Information',
};

/** The bell in the header: what the bank decided for this customer, then the messages of this session. */
export function NotificationBell() {
  const { history, unread: unreadHere, markRead, clear } = useNotificationHistory();
  const bank = useMyNotifications();
  const unread = unreadHere + bank.unread;
  const [open, setOpen] = useState(false);
  const container = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) {
      return;
    }
    const onPointerDown = (event: PointerEvent) => {
      if (!container.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false);
        button.current?.focus();
      }
    };
    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [open]);

  // Messages that arrive while the panel is open are being read.
  useEffect(() => {
    if (open && unreadHere > 0) {
      markRead();
    }
  }, [open, unreadHere, markRead]);

  const { unreadIds, markBankRead } = bank;
  useEffect(() => {
    if (open && unreadIds) {
      markBankRead(unreadIds.split(','));
    }
  }, [open, unreadIds, markBankRead]);

  return (
    <div className={styles.bell} ref={container}>
      <button
        ref={button}
        type="button"
        className={styles.button}
        aria-expanded={open}
        aria-controls="notification-panel"
        aria-label={unread > 0 ? `Notifications, ${unread} unread` : 'Notifications'}
        onClick={() => setOpen((value) => !value)}
      >
        <span aria-hidden="true">🔔</span>
        {unread > 0 && (
          <span className={styles.count} aria-hidden="true">
            {unread}
          </span>
        )}
      </button>
      {open && (
        <section id="notification-panel" className={styles.panel} aria-label="Notifications">
          <div className="spread">
            <strong>Notifications</strong>
            {history.length > 0 && (
              <button
                type="button"
                className="button button--secondary button--small"
                onClick={clear}
              >
                Clear all
              </button>
            )}
          </div>
          {bank.items.length > 0 && (
            <ul className={styles.list}>
              {bank.items.map((n) => {
                const { tone, text, to } = describeNotification(n);
                return (
                  <li key={n.id} className={cx(styles.item, styles[tone])}>
                    <Link to={to} className={styles.link} onClick={() => setOpen(false)}>
                      <span className="visually-hidden">{KIND_LABELS[tone]}: </span>
                      {text}
                    </Link>
                    <span className="muted small">{relativeTime(n.createdAtUtc)}</span>
                  </li>
                );
              })}
            </ul>
          )}
          {history.length === 0 ? (
            bank.items.length === 0 && (
              <p className="muted small">Nothing new. Decisions and messages appear here.</p>
            )
          ) : (
            <ul className={styles.list}>
              {history.map((n) => (
                <li key={n.id} className={cx(styles.item, styles[n.kind])}>
                  <span>
                    <span className="visually-hidden">{KIND_LABELS[n.kind]}: </span>
                    {n.message}
                  </span>
                  <span className="muted small">{relativeTime(new Date(n.at).toISOString())}</span>
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </div>
  );
}
