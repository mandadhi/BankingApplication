import { useSyncExternalStore } from 'react';
import { notifications } from './notificationStore';

export function useNotifications() {
  const items = useSyncExternalStore(notifications.subscribe, notifications.getAll);
  return { items, dismiss: notifications.dismiss };
}

/** Everything raised in this session, for the bell. */
export function useNotificationHistory() {
  const history = useSyncExternalStore(notifications.subscribe, notifications.getHistory);
  const unread = useSyncExternalStore(notifications.subscribe, notifications.getUnread);
  return {
    history,
    unread,
    markRead: notifications.markRead,
    clear: notifications.clearHistory,
  };
}
