import { humanize } from './humanize';
import { buildQueryString } from './queryString';

describe('shared helpers', () => {
  it('humanizes PascalCase values', () => {
    expect(humanize('PendingApproval')).toBe('Pending approval');
    expect(humanize(null)).toBe('');
  });

  it('builds a query string from populated values only', () => {
    expect(buildQueryString({ status: 'Active', branchCode: null, q: '', page: 2 })).toBe(
      '?status=Active&page=2',
    );
    expect(buildQueryString({ a: undefined })).toBe('');
  });
});
