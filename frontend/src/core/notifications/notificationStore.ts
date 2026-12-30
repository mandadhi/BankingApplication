export interface Notification {
  readonly id: number;
  readonly kind: 'error' | 'success' | 'info';
  readonly message: string;
  /** When it was raised (epoch milliseconds). */
  readonly at: number;
}

export interface NotificationStore {
  /** On screen right now. */
  getAll(): readonly Notification[];
  /** Everything raised since sign-in, newest first, also after it left the screen. */
  getHistory(): readonly Notification[];
  /** How many of the history the user has not opened yet. */
  getUnread(): number;
  markRead(): void;
  clearHistory(): void;
  error(message: string): void;
  success(message: string): void;
  info(message: string): void;
  /** On screen only: for messages the bell lists from elsewhere. */
  announce(kind: Notification['kind'], message: string): void;
  dismiss(id: number): void;
  subscribe(listener: () => void): () => void;
}

const MAX_HISTORY = 50;

/**
 * Notifications rendered by the shell: briefly in an aria-live region, then kept for the session behind the bell.
 * Usable outside React.
 */
export function createNotificationStore(autoDismissMs = 8000, max = 5): NotificationStore {
  let nextId = 1;
  let items: readonly Notification[] = [];
  let history: readonly Notification[] = [];
  let unread = 0;
  const listeners = new Set<() => void>();

  const set = (next: readonly Notification[]): void => {
    items = next;
    notify();
  };

  const notify = (): void => listeners.forEach((listener) => listener());

  const dismiss = (id: number): void => set(items.filter((n) => n.id !== id));

  const push = (kind: Notification['kind'], message: string, keep = true): void => {
    // Collapse duplicates (e.g. several parallel requests failing for the same reason).
    if (items.some((n) => n.message === message)) {
      return;
    }
    const id = nextId++;
    const notification = { id, kind, message, at: Date.now() };
    if (keep) {
      history = [notification, ...history].slice(0, MAX_HISTORY);
      unread = Math.min(unread + 1, MAX_HISTORY);
    }
    set([...items, notification].slice(-max));
    setTimeout(() => dismiss(id), autoDismissMs);
  };

  return {
    getAll: () => items,
    getHistory: () => history,
    getUnread: () => unread,
    markRead() {
      if (unread > 0) {
        unread = 0;
        notify();
      }
    },
    clearHistory() {
      history = [];
      unread = 0;
      notify();
    },
    error: (message) => push('error', message),
    success: (message) => push('success', message),
    info: (message) => push('info', message),
    announce: (kind, message) => push(kind, message, false),
    dismiss,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}

export const notifications = createNotificationStore();
