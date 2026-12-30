import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { OperationsPermissions as P } from './types/operations';

const handle = (title: string): RouteHandle => ({ title, breadcrumb: title });

/** Child routes mounted at /workspace. Each page group declares the permission of the role it serves. */
export const operationsRoutes: RouteObject[] = [
  guardedRoute(P.tasksWork, [
    {
      path: 'my-work',
      handle: handle('My work'),
      lazy: async () => ({ Component: (await import('./pages/MyWorkPage/MyWorkPage')).MyWorkPage }),
    },
  ]),
  guardedRoute(P.tasksManage, [
    {
      path: 'team',
      handle: handle('Team'),
      lazy: async () => ({ Component: (await import('./pages/TeamPage/TeamPage')).TeamPage }),
    },
  ]),
  guardedRoute(P.insightsBranch, [
    {
      path: 'performance',
      handle: handle('Branch performance'),
      lazy: async () => ({
        Component: (await import('./pages/BranchPerformancePage/BranchPerformancePage'))
          .BranchPerformancePage,
      }),
    },
  ]),
  guardedRoute(P.insightsRead, [
    {
      path: 'insights',
      handle: handle('Insights'),
      lazy: async () => ({
        Component: (await import('./pages/InsightsPage/InsightsPage')).InsightsPage,
      }),
    },
  ]),
  guardedRoute(P.targetsManage, [
    {
      path: 'targets',
      handle: handle('Targets'),
      lazy: async () => ({
        Component: (await import('./pages/TargetsPage/TargetsPage')).TargetsPage,
      }),
    },
  ]),
  guardedRoute(P.employeesRead, [
    {
      path: 'employees',
      handle: handle('Employees'),
      lazy: async () => ({
        Component: (await import('./pages/EmployeesPage/EmployeesPage')).EmployeesPage,
      }),
    },
  ]),
];
