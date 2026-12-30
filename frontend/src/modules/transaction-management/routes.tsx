import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { TransactionPermissions as P } from './types/transaction';

const handle = (title: string): RouteHandle => ({ title, breadcrumb: title });

/** Child routes mounted at /transactions. */
export const transactionRoutes: RouteObject[] = [
  guardedRoute(P.browse, [
    {
      index: true,
      handle: handle('Transactions'),
      lazy: async () => ({
        Component: (await import('./pages/TransactionsDashboardPage/TransactionsDashboardPage'))
          .TransactionsDashboardPage,
      }),
    },
    {
      path: 'history',
      handle: handle('History'),
      lazy: async () => ({
        Component: (await import('./pages/TransactionHistoryPage/TransactionHistoryPage'))
          .TransactionHistoryPage,
      }),
    },
    {
      path: 'reports',
      handle: handle('Money in and out'),
      lazy: async () => ({
        Component: (await import('./pages/MoneyFlowPage/MoneyFlowPage')).MoneyFlowPage,
      }),
    },
  ]),
  // Employees reach one transaction from a customer, an account or a receipt.
  guardedRoute(P.read, [
    {
      path: ':transactionId',
      handle: handle('Transaction'),
      lazy: async () => ({
        Component: (await import('./pages/TransactionDetailsPage/TransactionDetailsPage'))
          .TransactionDetailsPage,
      }),
    },
  ]),
  guardedRoute(P.readLimits, [
    {
      path: 'limits',
      handle: handle('Limits'),
      lazy: async () => ({
        Component: (await import('./pages/TransactionLimitsPage/TransactionLimitsPage'))
          .TransactionLimitsPage,
      }),
    },
  ]),
  guardedRoute(P.postCash, [
    {
      path: 'deposit',
      handle: handle('New deposit'),
      lazy: async () => ({
        Component: (await import('./pages/MoveMoneyPages/MoveMoneyPages')).DepositPage,
      }),
    },
    {
      path: 'withdraw',
      handle: handle('New withdrawal'),
      lazy: async () => ({
        Component: (await import('./pages/MoveMoneyPages/MoveMoneyPages')).WithdrawalPage,
      }),
    },
  ]),
  guardedRoute(P.transfer, [
    {
      path: 'transfer',
      handle: handle('Between my accounts'),
      lazy: async () => ({
        Component: (await import('./pages/MoveMoneyPages/MoveMoneyPages')).TransferPage,
      }),
    },
  ]),
];
