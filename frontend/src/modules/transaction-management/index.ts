import type { FeatureModule } from '@/core/modules';
import { transactionRoutes } from './routes';
import { TransactionPermissions as P } from './types/transaction';

/**
 * Transaction Management: totals, history and details of every money movement, deposits and withdrawals for staff,
 * transfers between a customer's own accounts, reversals and limits.
 */
export const transactionManagementModule: FeatureModule = {
  id: 'transaction-management',
  basePath: 'transactions',
  breadcrumb: '',
  navigation: [
    // Deposits and withdrawals are on the menu as Cash desk (Fund Transfer).
    // Customers have these pages under their own Transactions entry and as a tab of Send money (Fund Transfer).
    {
      label: 'Transactions',
      path: '/transactions',
      icon: '⇅',
      permission: P.browse,
      hiddenWith: P.transfer,
      order: 33,
    },
    {
      label: 'Limits',
      path: '/transactions/limits',
      icon: '⊟',
      permission: P.manageLimits,
      order: 44,
    },
  ],
  routes: transactionRoutes,
};

export { SendMoneyTabs, TransactionTabs } from './components/Tabs/Tabs';
export { CustomerActivity } from './components/CustomerActivity/CustomerActivity';
export { TransactionPermissions } from './types/transaction';
