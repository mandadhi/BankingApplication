import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { jsonResponse, mockFetch, renderRoutes } from '@/test/helpers';
import type { AccountDetails, ClosureRequest } from '../../types/account';
import { CloseAccount, ClosureStatus } from './CloseAccount';

const account: AccountDetails = {
  accountId: 'a1',
  accountNumber: '100000000107',
  customerId: 'c1',
  accountTypeCode: 'SAVINGS',
  currency: 'USD',
  branchCode: 'BR001',
  status: 'Active',
  requestedAtUtc: '2026-12-01T09:00:00Z',
  activatedAtUtc: '2026-12-02T09:00:00Z',
  closedAtUtc: null,
  statusHistory: [],
};
const asked: ClosureRequest = {
  status: 'Pending',
  reason: 'x',
  requestedAtUtc: '2026-12-30T09:00:00Z',
  decidedAtUtc: null,
  decisionReason: null,
};

function open(ledgerBalance: number, closureRequest: ClosureRequest | null = null) {
  const fetch = mockFetch((_, init) =>
    init.method === 'POST'
      ? new Response(null, { status: 204 })
      : jsonResponse({ ledgerBalance, currency: 'USD' }),
  );
  const shown = { ...account, closureRequest };
  renderRoutes([
    {
      path: '/',
      element: (
        <>
          <ClosureStatus account={shown} />
          <CloseAccount account={shown} />
        </>
      ),
    },
  ]);
  const posted = () => fetch.mock.calls.filter(([, init]) => init?.method === 'POST');
  return { posted, user: userEvent.setup() };
}

const start = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.click(screen.getByText('More options'));
  await user.click(screen.getByRole('button', { name: 'Close this account' }));
  return within(screen.getByRole('dialog', { name: 'Close this account?' }));
};

describe('CloseAccount', () => {
  it('asks for confirmation about this one account before anything is sent', async () => {
    const { posted, user } = open(0);
    let dialog = await start(user);
    expect(dialog.getByText('100000000107')).toBeInTheDocument();
    expect(await dialog.findByRole('button', { name: 'Yes, close it' })).toBeDisabled();
    await user.click(dialog.getByRole('button', { name: 'Keep my account' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(posted()).toHaveLength(0);

    await user.click(screen.getByRole('button', { name: 'Close this account' }));
    dialog = within(screen.getByRole('dialog'));
    await user.type(await dialog.findByLabelText('Why are you closing it?'), 'Moving abroad');
    await user.click(dialog.getByRole('button', { name: 'Yes, close it' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(String(posted()[0][0])).toMatch(/accounts\/a1\/closure$/);
    expect(posted()[0][1]!.body).toBe('{"reason":"Moving abroad"}');
  });

  it('asks to move the money first', async () => {
    const { user } = open(12.5);
    const dialog = await start(user);
    expect(await dialog.findByText(/still \$12\.50 in this account/)).toBeInTheDocument();
    expect(dialog.queryByRole('button', { name: 'Yes, close it' })).not.toBeInTheDocument();
  });

  it('shows a waiting request, which can be withdrawn, instead of the option', async () => {
    const { posted, user } = open(0, asked);
    expect(screen.queryByText('More options')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Keep my account' }));
    expect(String(posted()[0][0])).toMatch(/closure\/withdraw$/);
  });

  it('shows why the branch declined', () => {
    open(0, { ...asked, status: 'Declined', decisionReason: 'Return the card first' });
    expect(screen.getByRole('status')).toHaveTextContent('Return the card first');
  });
});
