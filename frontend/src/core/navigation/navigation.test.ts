import { collectNavigation, type FeatureModule } from '../modules';
import { activeNavigationPath, visibleNavigation, type NavigationItem } from './navigation';

describe('navigation', () => {
  const accounts: NavigationItem = {
    label: 'Accounts',
    path: '/accounts',
    icon: 'a',
    permission: 'accounts.read',
    order: 10,
  };
  const reports: NavigationItem = { label: 'Reports', path: '/reports', icon: 'r', order: 5 };
  const loans: NavigationItem = {
    label: 'Loans',
    path: '/loans',
    icon: 'l',
    permission: 'loans.read',
    order: 20,
  };
  const moduleWith = (id: string, navigation: NavigationItem[]): FeatureModule => ({
    id,
    basePath: id,
    breadcrumb: id,
    navigation,
    routes: [],
  });

  it('collects entries contributed independently by several modules', () => {
    const items = collectNavigation([
      moduleWith('a', [accounts]),
      moduleWith('b', [reports, loans]),
    ]);
    expect(items.map((i) => i.label)).toEqual(['Accounts', 'Reports', 'Loans']);
  });

  it('highlights only the most specific entry', () => {
    const covering = { ...reports, covers: ['/transactions'] };
    expect(activeNavigationPath([covering], '/transactions/history')).toBe(reports.path);
    const history = { ...accounts, path: '/accounts/closed' };
    expect(activeNavigationPath([accounts, history], '/accounts/closed')).toBe('/accounts/closed');
    expect(activeNavigationPath([accounts, history], '/accounts/42')).toBe('/accounts');
    expect(activeNavigationPath([accounts, history], '/accounts-old')).toBeNull();
  });

  it('shows only permitted entries, in order', () => {
    const visible = visibleNavigation([accounts, reports, loans], new Set(['accounts.read']));
    expect(visible.map((i) => i.label)).toEqual(['Reports', 'Accounts']);
    const quiet = { ...reports, hiddenWith: 'accounts.read' };
    expect(visibleNavigation([quiet], new Set(['accounts.read']))).toEqual([]);
    expect(visibleNavigation([quiet], new Set())).toEqual([quiet]);
  });
});
