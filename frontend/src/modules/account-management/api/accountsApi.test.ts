import { jsonResponse, mockFetch } from '@/test/helpers';
import { accountsApi } from './accountsApi';

describe('accountsApi', () => {
  it('requests the configured API with only the populated filters', async () => {
    const fetchMock = mockFetch(() =>
      jsonResponse({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 }),
    );

    const result = await accountsApi.list({
      status: 'Active',
      branchCode: null,
      page: 2,
      pageSize: 20,
    });

    const url = new URL(fetchMock.mock.calls[0][0] as string, 'http://localhost');
    expect(url.pathname).toBe('/api/v1/accounts');
    expect(url.searchParams.get('status')).toBe('Active');
    expect(url.searchParams.has('branchCode')).toBe(false);
    expect(url.searchParams.get('page')).toBe('2');
    expect(result.page).toBe(2);
  });
});
