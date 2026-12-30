import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { jsonResponse, mockFetch, renderRoutes } from '@/test/helpers';
import { TransactionForm } from './TransactionForm';

const account = (id: string, last: string, currency = 'USD') => ({
  accountId: id,
  maskedAccountNumber: `********${last}`,
  customerId: 'c',
  accountTypeCode: 'SAVINGS',
  currency,
  branchCode: 'BR001',
  status: 'Active',
  requestedAtUtc: '2026-01-15T09:00:00Z',
});

/** Answers reads; every POST gets the next of `posts` (a thrown error is a network failure). */
function server(...posts: (Response | Error)[]) {
  return mockFetch((url, init) => {
    if (init.method === 'POST') {
      const next = posts.shift()!;
      if (next instanceof Error) {
        throw next;
      }
      return next;
    }
    if (url.includes('/balance')) {
      return jsonResponse({ accountId: 'a', ledgerBalance: 100, currency: 'USD' });
    }
    if (url.includes('/limits')) {
      return jsonResponse([
        { type: 'Withdrawal', currency: 'USD', perTransaction: 80, daily: 500 },
        { type: 'Transfer', currency: 'USD', perTransaction: 80, daily: 500 },
      ]);
    }
    return jsonResponse({
      items: [account('a', '0107'), account('b', '0115'), account('e', '0123', 'EUR')],
      page: 1,
      pageSize: 100,
      totalCount: 3,
      totalPages: 1,
    });
  });
}

const completed = () =>
  jsonResponse(
    { transactionId: 't', reference: 'TXN1', type: 'Withdrawal', amount: 50, currency: 'USD' },
    201,
  );
const refused = () =>
  jsonResponse(
    { title: 'Business rule violated', status: 422, detail: 'Not enough funds.', code: 'x' },
    422,
    { 'Content-Type': 'application/problem+json' },
  );
const posts = (fetch: ReturnType<typeof mockFetch>) =>
  fetch.mock.calls
    .filter(([, init]) => init?.method === 'POST')
    .map(([, init]) => ({
      key: new Headers(init!.headers).get('Idempotency-Key'),
      body: JSON.parse(String(init!.body)) as Record<string, unknown>,
    }));

const open = (operation: 'withdraw' | 'transfer') =>
  renderRoutes([{ path: '/', element: <TransactionForm operation={operation} /> }]);

async function fill(user: ReturnType<typeof userEvent.setup>, amount: string) {
  await user.selectOptions(await screen.findByLabelText('Account'), 'a');
  await screen.findByText(/Up to/);
  await user.type(screen.getByLabelText(/^Amount/), amount);
  await user.click(screen.getByRole('button', { name: 'Continue' }));
}

describe('TransactionForm', () => {
  it('asks for confirmation before moving money, then shows a receipt', async () => {
    const fetch = server(completed());
    const user = userEvent.setup();
    open('withdraw');
    await fill(user, '50');

    expect(screen.getByRole('heading', { name: 'Check the details' })).toBeInTheDocument();
    expect(posts(fetch)).toHaveLength(0);
    await user.click(screen.getByRole('button', { name: 'Confirm withdrawal' }));

    expect(await screen.findByText('Withdrawal completed')).toBeInTheDocument();
    expect(posts(fetch)[0].body).toEqual({
      accountId: 'a',
      amount: 50,
      currency: 'USD',
      description: null,
    });
  });

  it('stops amounts over the limit before review', async () => {
    const fetch = server();
    const user = userEvent.setup();
    open('withdraw');
    await fill(user, '81');
    expect(screen.getByRole('alert')).toHaveTextContent('limit for one transaction');
    expect(posts(fetch)).toHaveLength(0);
  });

  it('repeats the same key when the answer was lost', async () => {
    const fetch = server(new Error('offline'), completed());
    const user = userEvent.setup();
    open('withdraw');
    await fill(user, '50');
    await user.click(screen.getByRole('button', { name: 'Confirm withdrawal' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('will not be moved twice');
    await user.click(screen.getByRole('button', { name: 'Try again' }));
    await screen.findByText('Withdrawal completed');

    const [first, second] = posts(fetch);
    expect(first.key).toBeTruthy();
    expect(second.key).toBe(first.key);
  });

  it('uses a new key after a refusal', async () => {
    const fetch = server(refused(), completed());
    const user = userEvent.setup();
    open('withdraw');
    await fill(user, '50');
    await user.click(screen.getByRole('button', { name: 'Confirm withdrawal' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Not enough funds.');
    await user.click(screen.getByRole('button', { name: 'Change details' }));
    await user.click(screen.getByRole('button', { name: 'Continue' }));
    await user.click(screen.getByRole('button', { name: 'Confirm withdrawal' }));
    await screen.findByText('Withdrawal completed');

    const [first, second] = posts(fetch);
    expect(second.key).not.toBe(first.key);
  });

  it('offers only other accounts in the same currency as a destination', async () => {
    server();
    const user = userEvent.setup();
    open('transfer');
    await user.selectOptions(await screen.findByLabelText('From'), 'a');
    const options = [...(screen.getByLabelText('To') as HTMLSelectElement).options].map(
      (o) => o.value,
    );
    expect(options).toEqual(['', 'b']);
  });
});
