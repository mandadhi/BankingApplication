import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { jsonResponse, mockFetch, renderRoutes } from '@/test/helpers';
import type { Transaction, TransactionDetails } from '../types/transaction';
import { TransactionDetailsPage } from './TransactionDetailsPage/TransactionDetailsPage';
import { TransactionHistoryPage } from './TransactionHistoryPage/TransactionHistoryPage';
import { TransactionsDashboardPage } from './TransactionsDashboardPage/TransactionsDashboardPage';

const deposit: Transaction = {
  transactionId: 't1',
  reference: 'TXN261230AAAAAAAAAA',
  type: 'Deposit',
  status: 'Completed',
  channel: 'Branch',
  sourceAccountId: null,
  sourceAccountMasked: null,
  destinationAccountId: 'a',
  destinationAccountMasked: '********0107',
  amount: 75,
  currency: 'USD',
  destinationAmount: 75,
  destinationCurrency: 'USD',
  description: null,
  initiatedBy: null,
  initiatedAtUtc: '2026-12-30T09:00:00Z',
  completedAtUtc: '2026-12-30T09:00:00Z',
  failureCode: null,
  failureReason: null,
};
const page = { items: [deposit], page: 1, pageSize: 20, totalCount: 41, totalPages: 3 };
const none = { count: 0, amount: 0 };

describe('transaction pages', () => {
  it('shows totals per currency without adding currencies together', async () => {
    mockFetch((url) =>
      url.includes('/summary')
        ? jsonResponse({
            from: '2026-12-29',
            to: '2026-12-30',
            totalCount: 3,
            successfulCount: 2,
            failedCount: 1,
            reversedCount: 0,
            countByStatus: { Completed: 2, Failed: 1 },
            currencies: [
              {
                currency: 'EUR',
                deposits: { count: 1, amount: 20 },
                withdrawals: none,
                transfers: none,
              },
              {
                currency: 'USD',
                deposits: { count: 1, amount: 75 },
                withdrawals: none,
                transfers: none,
              },
            ],
            byDate: [
              {
                date: '2026-12-30',
                currency: 'EUR',
                deposits: 20,
                withdrawals: 0,
                transfers: 0,
                count: 1,
              },
              {
                date: '2026-12-30',
                currency: 'USD',
                deposits: 75,
                withdrawals: 0,
                transfers: 0,
                count: 1,
              },
            ],
          })
        : jsonResponse(page),
    );
    const user = userEvent.setup();
    renderRoutes([{ path: '/', element: <TransactionsDashboardPage /> }]);

    expect(await screen.findByLabelText('Totals in EUR')).toHaveTextContent('€20.00');
    await user.selectOptions(screen.getByLabelText('Currency'), 'USD');
    expect(screen.getByLabelText('Totals in USD')).toHaveTextContent('$75.00');
    expect(screen.getByRole('button', { name: /Dec 30: deposits \$75\.00/ })).toBeInTheDocument();
  });

  it('sends filters, sorting and pages to the API', async () => {
    const fetch = mockFetch(() => jsonResponse(page));
    const user = userEvent.setup();
    renderRoutes([{ path: '/', element: <TransactionHistoryPage /> }]);
    const last = () =>
      fetch.mock.calls
        .map(([url]) => String(url))
        .findLast((url) => url.includes('/transactions?'));

    await user.selectOptions(await screen.findByLabelText('Status'), 'Failed');
    await user.type(screen.getByLabelText('Reference'), 'TXN26{Enter}');
    await waitFor(() => expect(last()).toMatch(/status=Failed.*reference=TXN26/));
    await user.click(await screen.findByRole('button', { name: /^Amount/ }));
    await waitFor(() => expect(last()).toContain('sort=Amount&descending=true'));
    await user.click(screen.getByRole('button', { name: 'Next' }));
    await waitFor(() => expect(last()).toContain('page=2'));
  });

  it('hides what the user may not see, and reverses only with a reason and confirmation', async () => {
    let details: TransactionDetails = {
      transaction: deposit,
      ledgerEntries: null,
      reversal: null,
      auditTrail: null,
      canReverse: false,
    };
    const fetch = mockFetch((_, init) => jsonResponse(init.method === 'POST' ? deposit : details));
    const routes = [{ path: '/:transactionId', element: <TransactionDetailsPage /> }];
    const first = renderRoutes(routes, ['/t1']);
    expect(await screen.findByText('$75.00')).toBeInTheDocument();
    expect(screen.queryByText('Ledger entries')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Reverse transaction' })).not.toBeInTheDocument();
    first.unmount();

    details = { ...details, canReverse: true };
    const user = userEvent.setup();
    renderRoutes(routes, ['/t1']);
    const button = await screen.findByRole('button', { name: 'Reverse transaction' });
    await user.type(screen.getByLabelText('Reason'), 'typo');
    expect(button).toBeDisabled();
    await user.click(screen.getByRole('checkbox'));
    await user.click(button);
    const post = fetch.mock.calls.find(([, init]) => init?.method === 'POST')!;
    expect(String(post[0])).toContain('/transactions/t1/reverse');
    expect(post[1]!.body).toBe('{"reason":"typo"}');
  });
});
