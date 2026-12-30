import type { FeatureModule } from '@/core/modules';
import { transferRoutes } from './routes';
import { TransferPermissions as P } from './types/transfer';

/**
 * Fund Transfer: the customer's money (overview, statements, sending money within the bank or to other banks)
 * and the staff side (high-value transfer reviews, the cash desk, transfer monitoring).
 */
export const fundTransferModule: FeatureModule = {
  id: 'fund-transfer',
  basePath: 'money',
  breadcrumb: '',
  navigation: [
    { label: 'Overview', path: '/money/overview', icon: '⌂', permission: P.initiate, order: 1 },
    {
      label: 'Send money',
      path: '/money/send',
      covers: ['/transactions/transfer'],
      icon: '⇄',
      permission: P.initiate,
      order: 2,
    },
    {
      label: 'Transactions',
      path: '/money/activity',
      covers: ['/transactions'],
      icon: '☰',
      permission: P.initiate,
      order: 3,
    },
    {
      label: 'Transfer reviews',
      path: '/money/reviews',
      icon: '⚑',
      permission: P.review,
      order: 11,
    },
    { label: 'Cash desk', path: '/money/cash-desk', icon: '¤', permission: P.cashPost, order: 12 },
    {
      label: 'Transfers',
      path: '/money/transfers',
      icon: '⇆',
      permission: P.browse,
      order: 32,
    },
  ],
  routes: transferRoutes,
};

export { TransferPermissions } from './types/transfer';
export { convertAmount, crossRate, CURRENCIES, formatRate, type Currency } from './lib/fx';
export { ExchangeRatesPanel } from './components/ExchangeRatesPanel/ExchangeRatesPanel';
export { PartnerBanksPanel } from './components/PartnerBanksPanel/PartnerBanksPanel';
