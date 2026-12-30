import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { TransferPermissions as P } from './types/transfer';

const handle = (title: string): RouteHandle => ({ title, breadcrumb: title });

/** Child routes mounted at /money: balances, statements, transfers and the cash desk. */
export const transferRoutes: RouteObject[] = [
  guardedRoute(P.initiate, [
    {
      path: 'overview',
      handle: handle('Overview'),
      lazy: async () => ({
        Component: (await import('./pages/OverviewPage/OverviewPage')).OverviewPage,
      }),
    },
    {
      path: 'send',
      handle: handle('Send money'),
      lazy: async () => ({
        Component: (await import('./pages/SendMoneyPage/SendMoneyPage')).SendMoneyPage,
      }),
    },
    {
      path: 'activity',
      handle: handle('Activity'),
      lazy: async () => ({
        Component: (await import('./pages/ActivityPage/ActivityPage')).ActivityPage,
      }),
    },
  ]),
  guardedRoute(P.read, [
    {
      path: 'accounts/:accountId',
      handle: handle('Statement'),
      lazy: async () => ({
        Component: (await import('./pages/AccountStatementPage/AccountStatementPage'))
          .AccountStatementPage,
      }),
    },
  ]),
  guardedRoute(P.review, [
    {
      path: 'reviews',
      handle: handle('Transfer reviews'),
      lazy: async () => ({
        Component: (await import('./pages/TransferReviewsPage/TransferReviewsPage'))
          .TransferReviewsPage,
      }),
    },
  ]),
  guardedRoute(P.cashPost, [
    {
      path: 'cash-desk',
      handle: handle('Cash desk'),
      lazy: async () => ({
        Component: (await import('./pages/CashDeskPage/CashDeskPage')).CashDeskPage,
      }),
    },
  ]),
  guardedRoute(P.browse, [
    {
      path: 'transfers',
      handle: handle('Transfers'),
      lazy: async () => ({
        Component: (await import('./pages/StaffTransfersPage/StaffTransfersPage'))
          .StaffTransfersPage,
      }),
    },
  ]),
];
