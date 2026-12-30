import type { RouteObject } from 'react-router';
import { guardedRoute } from '@/core/auth';
import type { RouteHandle } from '@/core/modules';
import { CustomerPermissions } from './types/customer';

/** Child routes mounted at /customers. */
export const customerRoutes: RouteObject[] = [
  guardedRoute(CustomerPermissions.self, [
    {
      path: 'profile',
      handle: { title: 'My profile', breadcrumb: 'My profile' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/MyProfilePage/MyProfilePage')).MyProfilePage,
      }),
    },
    {
      path: 'profile/edit',
      handle: { title: 'Edit my details', breadcrumb: 'Edit my details' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/EditMyProfilePage/EditMyProfilePage')).EditMyProfilePage,
      }),
    },
    {
      path: 'onboarding',
      handle: { title: 'Verification', breadcrumb: 'Verification' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/OnboardingPage/OnboardingPage')).OnboardingPage,
      }),
    },
  ]),
  guardedRoute(CustomerPermissions.register, [
    {
      path: 'new',
      handle: { title: 'Register a customer', breadcrumb: 'Register' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/RegisterCustomerPage/RegisterCustomerPage'))
          .RegisterCustomerPage,
      }),
    },
    {
      path: ':customerId/edit',
      handle: { title: 'Edit customer', breadcrumb: 'Edit customer' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/EditCustomerPage/EditCustomerPage')).EditCustomerPage,
      }),
    },
  ]),
  guardedRoute(CustomerPermissions.read, [
    {
      index: true,
      handle: { title: 'Customers', breadcrumb: 'Customers' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/CustomersDirectoryPage/CustomersDirectoryPage'))
          .CustomersDirectoryPage,
      }),
    },
    {
      path: 'applications',
      handle: {
        title: 'Customer applications',
        breadcrumb: 'Customer applications',
      } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/CustomerApplicationsPage/CustomerApplicationsPage'))
          .CustomerApplicationsPage,
      }),
    },
    {
      path: 'applications/:applicationId',
      handle: {
        title: 'Customer application',
        breadcrumb: 'Customer applications',
      } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/CustomerApplicationPage/CustomerApplicationPage'))
          .CustomerApplicationPage,
      }),
    },
    {
      path: ':customerId',
      handle: { title: 'Customer', breadcrumb: 'Customers' } satisfies RouteHandle,
      lazy: async () => ({
        Component: (await import('./pages/CustomerDetailPage/CustomerDetailPage'))
          .CustomerDetailPage,
      }),
    },
  ]),
];
