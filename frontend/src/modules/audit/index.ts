import type { FeatureModule } from '@/core/modules';
import { auditRoutes } from './routes';
import { AuditPermissions as P } from './types/audit';

/** Audit: what the auditor does, and the read-only trail of who did what. The auditor's home. */
export const auditModule: FeatureModule = {
  id: 'audit',
  basePath: 'audit',
  breadcrumb: '',
  navigation: [{ label: 'Audit', path: '/audit', icon: '🔍', permission: P.read, order: -2 }],
  routes: auditRoutes,
};
