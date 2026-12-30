import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { AuditPermissions as P } from './types/audit';

/** Child routes mounted at /audit. */
export const auditRoutes: RouteObject[] = [
  guardedRoute(P.read, [
    {
      index: true,
      handle: { title: 'Audit', breadcrumb: 'Audit' } satisfies RouteHandle,
      lazy: async () => ({ Component: (await import('./pages/AuditPage/AuditPage')).AuditPage }),
    },
  ]),
];
