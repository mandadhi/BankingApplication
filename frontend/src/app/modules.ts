import type { FeatureModule } from '@/core/modules';
import { accountManagementModule } from '@/modules/account-management';
import { administrationModule } from '@/modules/administration';
import { auditModule } from '@/modules/audit';
import { customerManagementModule } from '@/modules/customer-management';
import { fundTransferModule } from '@/modules/fund-transfer';
import { operationsModule } from '@/modules/operations';
import { transactionManagementModule } from '@/modules/transaction-management';

/**
 * The feature modules enabled in this application. Adding a module = one import and one entry here; its routes,
 * navigation and permissions come from its FeatureModule description. Each user lands on the first navigation
 * entry their permissions allow (customers: Overview, tellers: My work, managers: Team, admins: Insights,
 * auditors: Audit).
 */
export const featureModules: readonly FeatureModule[] = [
  operationsModule,
  fundTransferModule,
  transactionManagementModule,
  accountManagementModule,
  customerManagementModule,
  administrationModule,
  auditModule,
];
