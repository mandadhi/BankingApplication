import type { FeatureModule } from '@/core/modules';
import { customerRoutes } from './routes';
import { CustomerPermissions } from './types/customer';

/**
 * Customer Management: a customer's own profile, documents and onboarding application; for staff the customer
 * directory, registration, identity checks, application reviews and joint holders.
 */
export const customerManagementModule: FeatureModule = {
  id: 'customer-management',
  basePath: 'customers',
  breadcrumb: '',
  navigation: [
    {
      label: 'Customers',
      path: '/customers',
      icon: '👤',
      permission: CustomerPermissions.read,
      order: 31,
    },
    {
      label: 'Customer applications',
      path: '/customers/applications',
      icon: '✎',
      permission: CustomerPermissions.register,
      order: 10.2,
    },
    {
      label: 'My profile',
      path: '/customers/profile',
      icon: '👤',
      permission: CustomerPermissions.self,
      order: 60,
    },
  ],
  routes: customerRoutes,
};

export { CustomerProfileCard } from './components/CustomerProfileCard/CustomerProfileCard';
export { ProfileForm } from './components/ProfileForm/ProfileForm';
export { useCustomer, useMyProfile } from './hooks/useCustomers';
export { useMyNotifications } from './hooks/useMyNotifications';
export { describeNotification } from './lib/notifications';
export { CustomerPermissions } from './types/customer';
export type { CustomerProfile } from './types/customer';
