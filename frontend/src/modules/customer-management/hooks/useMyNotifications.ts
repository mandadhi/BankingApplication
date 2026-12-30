import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useRef } from 'react';
import { usePermissions } from '@/core/auth';
import { notifications } from '@/core/notifications';
import { LIVE_REFRESH_MS } from '@/core/query';
import { customerKeys, customersApi } from '../api/customersApi';
import { describeNotification } from '../lib/notifications';
import { CustomerPermissions } from '../types/customer';

/**
 * What the bank decided about the signed-in customer. New ones also pop up on screen and refresh the page's data, so
 * an approval shows everywhere at once. Employees have none.
 */
export function useMyNotifications() {
  const queryClient = useQueryClient();
  const enabled = usePermissions().has(CustomerPermissions.self);
  const { data } = useQuery({
    queryKey: customerKeys.notifications,
    queryFn: ({ signal }) => customersApi.notifications(signal),
    enabled,
    refetchInterval: LIVE_REFRESH_MS,
  });
  const { mutate } = useMutation({
    mutationFn: (ids: readonly string[]) => customersApi.markNotificationsRead(ids),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: customerKeys.notifications }),
  });

  // Null until the first answer: what was already there is counted on the bell, not announced again.
  const known = useRef<ReadonlySet<string> | null>(null);
  useEffect(() => {
    if (!data) {
      return;
    }
    const seen = known.current;
    known.current = new Set(data.items.map((n) => n.id));
    const fresh = seen ? data.items.filter((n) => !n.isRead && !seen.has(n.id)) : [];
    if (fresh.length === 0) {
      return;
    }
    for (const n of fresh) {
      const { tone, text } = describeNotification(n);
      notifications.announce(tone, text);
    }
    void queryClient.invalidateQueries({
      predicate: (query) => query.queryKey[0] !== customerKeys.notifications[0],
    });
  }, [data, queryClient]);

  const items = data?.items ?? [];
  const markBankRead = useCallback((ids: readonly string[]) => mutate(ids), [mutate]);
  return {
    items,
    unread: data?.unread ?? 0,
    /** Comma-separated, so that it only changes when the ids do. */
    unreadIds: items
      .filter((n) => !n.isRead)
      .map((n) => n.id)
      .join(','),
    markBankRead,
  };
}
