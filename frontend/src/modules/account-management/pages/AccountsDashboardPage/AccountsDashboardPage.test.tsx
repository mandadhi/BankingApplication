import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import { renderRoutes } from '@/test/helpers';
import { accountsApi } from '../../api/accountsApi';
import type { AccountSummary } from '../../types/account';
import { AccountsDashboardPage } from './AccountsDashboardPage';

const page: PagedResult<AccountSummary> = {
  items: [
    {
      accountId: '1',
      maskedAccountNumber: '********0107',
      customerId: 'c',
      accountTypeCode: 'SAVINGS',
      currency: 'USD',
      branchCode: 'BR001',
      status: 'Active',
      requestedAtUtc: '2026-01-15T09:00:00Z',
    },
    {
      accountId: '2',
      maskedAccountNumber: '********0115',
      customerId: 'c',
      accountTypeCode: 'CURRENT',
      currency: 'EUR',
      branchCode: 'BR001',
      status: 'PendingApproval',
      requestedAtUtc: '2026-01-16T09:00:00Z',
    },
  ],
  page: 1,
  pageSize: 20,
  totalCount: 2,
  totalPages: 1,
};

/** The table links each account to its detail page, so the page renders inside a router. */
const renderPage = () => renderRoutes([{ path: '/', element: <AccountsDashboardPage /> }]);

describe('AccountsDashboardPage', () => {
  it('lists accounts with masked numbers and a status summary', async () => {
    vi.spyOn(accountsApi, 'list').mockResolvedValue(page);
    renderPage();

    const rows = within((await screen.findAllByRole('rowgroup'))[1]).getAllByRole('row');
    expect(rows).toHaveLength(2);
    expect(rows[0]).toHaveTextContent('********0107');
    expect(within(rows[0]).getByRole('link', { name: '********0107' })).toHaveAttribute(
      'href',
      '/accounts/1',
    );
    expect(screen.getByText('Accounts in scope')).toBeInTheDocument();
    expect(screen.getByText('Pending approval (this page)')).toBeInTheDocument();
  });

  it('shows the API error detail with a retry action', async () => {
    const error = new ApiError(
      503,
      'Dependency unavailable',
      'Accounts are temporarily unavailable.',
      'dependency_unavailable',
      {},
      'c1',
    );
    const list = vi.spyOn(accountsApi, 'list').mockRejectedValueOnce(error).mockResolvedValue(page);
    renderPage();

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('temporarily unavailable');

    await userEvent.click(within(alert).getByRole('button', { name: 'Try again' }));
    expect(await screen.findByText('********0107')).toBeInTheDocument();
    expect(list).toHaveBeenCalledTimes(2);
  });

  it('shows an empty state when nothing is in scope', async () => {
    vi.spyOn(accountsApi, 'list').mockResolvedValue({
      ...page,
      items: [],
      totalCount: 0,
      totalPages: 0,
    });
    renderPage();
    expect(await screen.findByText('No accounts match the current filter.')).toBeInTheDocument();
  });

  it('reloads from page 1 when the status filter changes', async () => {
    const list = vi.spyOn(accountsApi, 'list').mockResolvedValue(page);
    renderPage();
    await screen.findByText('********0107');

    await userEvent.click(screen.getByRole('button', { name: 'Frozen' }));
    expect(list).toHaveBeenLastCalledWith(
      { status: 'Frozen', branchCode: null, page: 1, pageSize: 20 },
      expect.anything(),
    );
    expect(screen.getByRole('button', { name: 'Frozen' })).toHaveAttribute('aria-pressed', 'true');
  });
});
