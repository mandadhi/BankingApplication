import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { authStore } from '@/core/auth';
import { jsonResponse, mockFetch, renderRoutes, validToken } from '@/test/helpers';
import { CustomerActivity } from './CustomerActivity';

const transaction = {
  transactionId: 't1',
  reference: 'TXN1',
  type: 'Withdrawal',
  status: 'Completed',
  channel: 'Branch',
  sourceAccountId: 'a1',
  sourceAccountMasked: '****0107',
  destinationAccountId: null,
  destinationAccountMasked: null,
  amount: 40,
  currency: 'USD',
  destinationAmount: 40,
  destinationCurrency: 'USD',
  description: null,
  initiatedBy: null,
  initiatedAtUtc: '2026-12-30T09:00:00Z',
  completedAtUtc: null,
  failureCode: null,
  failureReason: null,
};
const paged = (items: unknown[]) => ({
  items,
  page: 1,
  pageSize: 10,
  totalCount: items.length,
  totalPages: 1,
});

describe('CustomerActivity', () => {
  beforeEach(() => authStore.signInWithDevelopmentToken(validToken()));

  it('requests transactions only after the employee opens them, then per month, quarter or year', async () => {
    const fetch = mockFetch((url) => {
      if (url.includes('/transactions/flow'))
        return jsonResponse({
          period: url.includes('period=Year') ? 'Year' : 'Month',
          from: '2026-12-01',
          to: '2026-12-31',
          currencies: [
            {
              currency: 'USD',
              credited: { count: 2, amount: 100 },
              debited: { count: 1, amount: 40 },
              net: 60,
            },
          ],
          buckets: [{ start: '2026-12-01', currency: 'USD', credited: 100, debited: 40 }],
        });
      if (url.includes('/transactions?')) return jsonResponse(paged([transaction]));
      if (url.includes('/accounts?'))
        return jsonResponse(paged([{ accountId: 'a1', currency: 'USD' }]));
      return jsonResponse({
        subjectId: 'dev-teller',
        roles: ['Teller'],
        permissions: ['transactions.read'],
        scope: { isGlobal: false, customerId: null, branchCodes: ['BR001'] },
      });
    });
    const urls = () => fetch.mock.calls.map(([url]) => String(url));
    const user = userEvent.setup();
    renderRoutes([{ path: '/', element: <CustomerActivity customerId="c1" /> }]);

    const open = await screen.findByRole('button', { name: 'Show transactions' });
    expect(urls().some((u) => u.includes('/transactions'))).toBe(false);

    await user.click(open);
    expect(await screen.findByLabelText('Totals in USD')).toHaveTextContent(/\$100\.00.*\$40\.00/);
    expect(await screen.findByRole('cell', { name: /\$40\.00\s*Debited/ })).toBeInTheDocument();
    expect(
      urls()
        .filter((u) => /transactions(\?|\/flow)/.test(u))
        .every((u) => u.includes('customerId=c1')),
    ).toBe(true);

    await user.click(screen.getByRole('button', { name: 'Yearly' }));
    await waitFor(() => expect(urls().some((u) => u.includes('period=Year'))).toBe(true));
  });
});
