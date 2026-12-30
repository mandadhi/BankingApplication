import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { SettingsPermissions as P } from './types/settings';

const handle = (title: string): RouteHandle => ({ title, breadcrumb: title });

/** Child routes mounted at /admin. */
export const administrationRoutes: RouteObject[] = [
  guardedRoute(P.read, [
    {
      path: 'settings',
      handle: handle('Settings'),
      lazy: async () => ({
        Component: (await import('./pages/SettingsPage/SettingsPage')).SettingsPage,
      }),
    },
  ]),
];
