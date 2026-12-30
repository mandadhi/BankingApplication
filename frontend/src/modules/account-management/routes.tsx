import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { AccountPermissions as P } from './types/account';

const handle = (title: string, breadcrumb?: string): RouteHandle => ({
  title,
  breadcrumb: breadcrumb ?? title,
});

/** Child routes mounted at /accounts. Customer and staff pages are guarded by their own permissions. */
export const accountRoutes: RouteObject[] = [
  guardedRoute(P.apply, [
    {
      path: 'open',
      handle: handle('Open an account'),
      lazy: async () => ({
        Component: (await import('./pages/OpenAccountPage/OpenAccountPage')).OpenAccountPage,
      }),
    },
    {
      path: 'my-applications',
      handle: handle('My applications'),
      lazy: async () => ({
        Component: (await import('./pages/MyApplicationsPage/MyApplicationsPage'))
          .MyApplicationsPage,
      }),
    },
  ]),
  guardedRoute(P.close, [
    {
      path: 'closures',
      handle: handle('Closure requests'),
      lazy: async () => ({
        Component: (await import('./pages/ClosureRequestsPage/ClosureRequestsPage'))
          .ClosureRequestsPage,
      }),
    },
  ]),
  guardedRoute(P.approve, [
    {
      path: 'applications',
      handle: handle('Applications'),
      children: [
        {
          index: true,
          lazy: async () => ({
            Component: (await import('./pages/ApplicationsQueuePage/ApplicationsQueuePage'))
              .ApplicationsQueuePage,
          }),
        },
        {
          path: ':accountId',
          handle: handle('Review application', 'Review'),
          lazy: async () => ({
            Component: (await import('./pages/ApplicationReviewPage/ApplicationReviewPage'))
              .ApplicationReviewPage,
          }),
        },
      ],
    },
  ]),
  guardedRoute(P.readAny, [
    {
      index: true,
      handle: handle('Accounts'),
      lazy: async () => ({
        Component: (await import('./pages/AccountsDashboardPage/AccountsDashboardPage'))
          .AccountsDashboardPage,
      }),
    },
    {
      path: ':accountId',
      handle: handle('Account'),
      lazy: async () => ({
        Component: (await import('./pages/StaffAccountDetailPage/StaffAccountDetailPage'))
          .StaffAccountDetailPage,
      }),
    },
  ]),
];
