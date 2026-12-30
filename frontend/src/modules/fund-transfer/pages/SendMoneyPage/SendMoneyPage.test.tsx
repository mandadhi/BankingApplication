import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { jsonResponse, mockFetch, renderRoutes } from '@/test/helpers';
import type { Transfer } from '../../types/transfer';
import { SendMoneyPage } from './SendMoneyPage';

const sent = {
  transferId: 't1',
  reference: 'TRF1',
  type: 'Internal',
  status: 'Completed',
  beneficiaryName: 'Daniel O.',
  amount: 50,
  currency: 'USD',
  reviewedAtUtc: null,
  failureReason: null,
} as Transfer;

/** `answer` is what the bank says to the transfer; `later` is what the transfer looks like when asked again. */
function bank(answer: () => Response | Promise<Response>, later: Transfer = sent) {
  return mockFetch((url, init) => {
    if (url.includes('lookup')) {
      return jsonResponse({
        accountNumberMasked: '********0115',
        holderName: 'Daniel O.',
        currency: 'USD',
      });
    }
    if (init.method === 'POST') return answer();
    if (url.includes('/banks')) return jsonResponse([]);
    if (url.includes('/transfers/t1')) return jsonResponse(later);
    return jsonResponse({
      items: [
        {
          accountId: 'a',
          maskedAccountNumber: '********0107',
          accountTypeCode: 'SAVINGS',
          currency: 'USD',
          status: 'Active',
        },
      ],
      page: 1,
      pageSize: 50,
      totalCount: 1,
      totalPages: 1,
    });
  });
}

async function send() {
  const user = userEvent.setup();
  renderRoutes([{ path: '/', element: <SendMoneyPage /> }]);
  await user.type(await screen.findByLabelText("Recipient's account number"), '100000000115');
  await user.click(screen.getByRole('button', { name: 'Check' }));
  await screen.findByText('Daniel O.');
  await user.type(screen.getByLabelText('Amount (USD)'), '50');
  await user.click(screen.getByRole('button', { name: 'Continue' }));
  await user.click(screen.getByRole('button', { name: 'Send $50.00' }));
  return user;
}

describe('SendMoneyPage', () => {
  it('shows that the money is being sent, then that it arrived', async () => {
    let answer: (response: Response) => void = () => undefined;
    bank(() => new Promise<Response>((resolve) => (answer = resolve)));
    await send();
    expect(await screen.findByText('Sending your money…')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Send/ })).not.toBeInTheDocument();
    answer(jsonResponse(sent, 201));
    expect(await screen.findByRole('heading', { name: 'Money sent' })).toBeInTheDocument();
  });

  it('follows a transfer under review until it is decided', async () => {
    bank(() => jsonResponse({ ...sent, status: 'PendingReview' }, 201), {
      ...sent,
      status: 'Rejected',
      failureReason: 'Unknown recipient',
    });
    await send();
    expect(
      await screen.findByRole('heading', { name: 'Quick security check' }),
    ).toBeInTheDocument();
    expect(
      await screen.findByRole('heading', { name: 'Transfer declined' }, { timeout: 4000 }),
    ).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('Unknown recipient');
  });

  it('says that no money moved after a refusal, and keeps the details', async () => {
    bank(() =>
      jsonResponse({ title: 'Rule', status: 422, detail: 'Not enough funds.' }, 422, {
        'Content-Type': 'application/problem+json',
      }),
    );
    const user = await send();
    expect(await screen.findByRole('alert')).toHaveTextContent('Not enough funds.');
    expect(screen.getByRole('alert')).toHaveTextContent('No money was taken');
    await user.click(screen.getByRole('button', { name: 'Change details' }));
    expect(screen.getByLabelText('Amount (USD)')).toHaveValue('50');
  });

  it('does not offer to send again when the answer was lost', async () => {
    bank(() => {
      throw new Error('offline');
    });
    await send();
    expect(await screen.findByRole('alert')).toHaveTextContent('may have been sent');
    expect(screen.getByRole('link', { name: 'Check transactions' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Change details' })).not.toBeInTheDocument();
  });
});
