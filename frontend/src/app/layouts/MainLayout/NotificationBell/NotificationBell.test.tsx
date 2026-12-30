import { act, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { authStore } from '@/core/auth';
import { notifications } from '@/core/notifications';
import { jsonResponse, mockFetch, renderRoutes, validToken } from '@/test/helpers';
import { NotificationBell } from './NotificationBell';

const approved = {
  id: 'n1',
  kind: 'AccountOpened',
  relatedId: 'a1',
  detail: '0107',
  createdAtUtc: '2026-12-30T09:00:00Z',
  isRead: false,
};

function open(permissions: string[], items: unknown[] = []) {
  const fetch = mockFetch((url, init) => {
    if (init.method === 'POST') return new Response(null, { status: 204 });
    return url.endsWith('/me')
      ? jsonResponse({ subjectId: 'me', roles: [], permissions, scope: {} })
      : jsonResponse({ unread: items.length, items });
  });
  authStore.signInWithDevelopmentToken(validToken());
  const view = renderRoutes([
    {
      path: '/',
      element: (
        <>
          <NotificationBell />
          <p>elsewhere</p>
        </>
      ),
    },
    { path: '/money/accounts/a1', element: <p>account page</p> },
  ]);
  return { fetch, ...view };
}

describe('NotificationBell', () => {
  beforeEach(() => {
    notifications.clearHistory();
    notifications.getAll().forEach((n) => notifications.dismiss(n.id));
  });

  it('opens on click, shows the messages and resets the unread count', async () => {
    const user = userEvent.setup();
    open([]);
    act(() => notifications.success('Account frozen.'));

    await user.click(screen.getByRole('button', { name: 'Notifications, 1 unread' }));
    expect(screen.getByRole('region', { name: 'Notifications' })).toHaveTextContent(
      'Account frozen.',
    );
    expect(screen.getByRole('button', { name: 'Notifications' })).toHaveAttribute(
      'aria-expanded',
      'true',
    );

    await user.click(screen.getByRole('button', { name: 'Clear all' }));
    expect(screen.getByText(/Nothing new/)).toBeInTheDocument();
  });

  it('closes with Escape and with a click elsewhere', async () => {
    const user = userEvent.setup();
    open([]);
    const bell = screen.getByRole('button', { name: 'Notifications' });
    await user.click(bell);
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
    expect(bell).toHaveFocus();
    await user.click(bell);
    await user.click(screen.getByText('elsewhere'));
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
  });

  it('shows a customer the bank’s decisions, marks them as read and links to the page', async () => {
    const user = userEvent.setup();
    const { fetch } = open(['customers.self'], [approved]);
    await user.click(await screen.findByRole('button', { name: 'Notifications, 1 unread' }));
    await waitFor(() =>
      expect(fetch.mock.calls.find(([, init]) => init?.method === 'POST')?.[1]?.body).toBe(
        '{"ids":["n1"]}',
      ),
    );
    await user.click(screen.getByRole('link', { name: /account ending 0107 is approved/ }));
    expect(screen.getByText('account page')).toBeInTheDocument();
  });

  it('pops up a decision that arrives while the customer is signed in, but not older ones', async () => {
    const items: unknown[] = [approved];
    const { queryClient } = open(['customers.self'], items);
    await screen.findByRole('button', { name: 'Notifications, 1 unread' });
    expect(notifications.getAll()).toHaveLength(0);
    items.unshift({ ...approved, id: 'n2', kind: 'TransferDeclined', detail: 'USD 9,000.00' });
    await act(() => queryClient.refetchQueries({ queryKey: ['notifications'] }));
    await waitFor(() =>
      expect(notifications.getAll().map((n) => [n.kind, n.message])).toEqual([
        ['error', 'Your transfer of USD 9,000.00 was declined. No money was taken.'],
      ]),
    );
  });

  it('does not ask for employees', async () => {
    const { fetch } = open(['customers.read']);
    await waitFor(() => expect(fetch).toHaveBeenCalled());
    expect(fetch.mock.calls.every(([url]) => !String(url).includes('notifications'))).toBe(true);
  });
});
