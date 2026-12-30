import type { FeatureModule } from '@/core/modules';
import { accountRoutes } from './routes';
import { AccountPermissions as P } from './types/account';

/**
 * Public surface of the Account Management module. Code outside this folder imports only from this file
 * (enforced by ESLint). Customers apply for accounts and track them; staff review applications and manage
 * account lifecycles.
 */
export const accountManagementModule: FeatureModule = {
  id: 'account-management',
  basePath: 'accounts',
  breadcrumb: '',
  navigation: [
    {
      label: 'My applications',
      path: '/accounts/my-applications',
      covers: ['/accounts/open'],
      icon: '✎',
      permission: P.apply,
      order: 50,
    },
    {
      label: 'Applications',
      path: '/accounts/applications',
      icon: '✎',
      permission: P.approve,
      order: 10,
    },
    {
      label: 'Closure requests',
      path: '/accounts/closures',
      icon: '✕',
      permission: P.close,
      order: 10.5,
    },
    { label: 'Accounts', path: '/accounts', icon: '▤', permission: P.readAny, order: 30 },
  ],
  routes: accountRoutes,
};

export { CloseAccount, ClosureStatus } from './components/CloseAccount/CloseAccount';
export { CustomerAccounts } from './components/CustomerAccounts/CustomerAccounts';
export { ReasonAction } from './components/ReasonAction/ReasonAction';
export { useAccount, useAccountBalance, useAccounts } from './hooks/useAccounts';
export { ACCOUNT_STATUS_TONES } from './lib/status';
export { AccountPermissions, ACCOUNT_TYPE_NAMES } from './types/account';
export type { AccountStatus, AccountSummary } from './types/account';
