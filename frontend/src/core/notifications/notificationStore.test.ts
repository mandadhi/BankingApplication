import { createNotificationStore } from './notificationStore';

describe('notificationStore', () => {
  it('collapses duplicates, keeps the latest five and dismisses automatically', () => {
    vi.useFakeTimers();
    const store = createNotificationStore(1000);
    store.error('down');
    store.error('down');
    expect(store.getAll()).toHaveLength(1);

    for (let i = 0; i < 6; i++) store.info(`m${i}`);
    expect(store.getAll()).toHaveLength(5);

    vi.advanceTimersByTime(1000);
    expect(store.getAll()).toHaveLength(0);
    vi.useRealTimers();
  });

  it('keeps what left the screen in the history until it is cleared', () => {
    vi.useFakeTimers();
    const store = createNotificationStore(1000);
    store.success('saved');
    store.error('failed');
    vi.advanceTimersByTime(1000);
    expect(store.getAll()).toHaveLength(0);
    expect(store.getHistory().map((n) => n.message)).toEqual(['failed', 'saved']);
    expect(store.getUnread()).toBe(2);

    store.markRead();
    expect(store.getUnread()).toBe(0);
    expect(store.getHistory()).toHaveLength(2);
    store.clearHistory();
    expect(store.getHistory()).toHaveLength(0);
    vi.useRealTimers();
  });
});
