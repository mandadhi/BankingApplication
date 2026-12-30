import type { FeatureModule } from '@/core/modules';
import { administrationRoutes } from './routes';
import { SettingsPermissions as P } from './types/settings';

/**
 * Administration: the bank's runtime switches and limits (rendered from the API's setting definitions), exchange
 * rates and partner banks. Administrators edit; auditors read.
 */
export const administrationModule: FeatureModule = {
  id: 'administration',
  basePath: 'admin',
  breadcrumb: '',
  navigation: [
    { label: 'Settings', path: '/admin/settings', icon: '⚙', permission: P.read, order: 45 },
  ],
  routes: administrationRoutes,
};

export { SettingsPermissions } from './types/settings';
