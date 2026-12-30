import type { FeatureModule } from '@/core/modules';
import { operationsRoutes } from './routes';
import { OperationsPermissions as P } from './types/operations';

/**
 * Operations: the bank's internal work. Employees' task queues, the manager's live team board, branch
 * performance, and the admin's bank-wide insights, targets and staff directory.
 */
export const operationsModule: FeatureModule = {
  id: 'operations',
  basePath: 'workspace',
  breadcrumb: '',
  navigation: [
    {
      label: 'Insights',
      path: '/workspace/insights',
      icon: '◔',
      permission: P.insightsRead,
      order: -1,
    },
    { label: 'Team', path: '/workspace/team', icon: '👥', permission: P.tasksManage, order: 0 },
    { label: 'My work', path: '/workspace/my-work', icon: '☰', permission: P.tasksWork, order: 1 },
    {
      label: 'Branch performance',
      path: '/workspace/performance',
      icon: '↗',
      permission: P.insightsBranch,
      order: 2,
    },
    {
      label: 'Targets',
      path: '/workspace/targets',
      icon: '◎',
      permission: P.targetsManage,
      order: 40,
    },
    {
      label: 'Employees',
      path: '/workspace/employees',
      icon: '☷',
      permission: P.employeesRead,
      order: 41,
    },
  ],
  routes: operationsRoutes,
};

export { useBranches, useEmployees } from './hooks/useOperations';
export { OperationsPermissions } from './types/operations';
export type { Branch } from './types/operations';
