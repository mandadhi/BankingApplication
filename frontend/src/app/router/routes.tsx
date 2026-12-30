import type { RouteObject } from 'react-router';
import { RequirePermission, SignInPage, SignUpPage } from '@/core/auth';
import { RouteErrorPage } from '@/core/errors';
import { collectNavigation, type FeatureModule, type RouteHandle } from '@/core/modules';
import { AuthLayout } from '../layouts/AuthLayout/AuthLayout';
import { MainLayout } from '../layouts/MainLayout/MainLayout';
import { RootLayout } from '../layouts/RootLayout';
import { ForbiddenPage } from '../pages/ForbiddenPage';
import { NotFoundPage } from '../pages/NotFoundPage';
import { AppEntry } from './AppEntry';
import { HomeRedirect } from './HomeRedirect';

const handle = (value: RouteHandle) => value;

/**
 * Builds the route tree: public landing, sign-in and sign-up, then the authenticated shell with one branch per feature module. `/` sends
 * each user to the first navigation entry their permissions allow, so every role lands on its own home.
 */
export function buildRoutes(modules: readonly FeatureModule[]): RouteObject[] {
  const navigation = collectNavigation(modules);

  return [
    {
      element: <RootLayout />,
      errorElement: <RouteErrorPage />,
      children: [
        {
          path: 'sign-in',
          element: <AuthLayout />,
          children: [
            { index: true, element: <SignInPage />, handle: handle({ title: 'Sign in' }) },
          ],
        },
        {
          path: 'sign-up',
          element: <AuthLayout />,
          children: [
            { index: true, element: <SignUpPage />, handle: handle({ title: 'Open an account' }) },
          ],
        },
        {
          path: '/',
          // Signed-out visitors at `/` see the public landing page; everything else needs a session.
          element: <AppEntry shell={<MainLayout navigation={navigation} />} />,
          children: [
            { index: true, element: <HomeRedirect navigation={navigation} /> },
            ...modules.map((module): RouteObject => ({
              path: module.basePath,
              element: <RequirePermission permission={module.permission} />,
              handle: handle({ breadcrumb: module.breadcrumb }),
              children: module.routes,
            })),
            {
              path: 'forbidden',
              element: <ForbiddenPage />,
              handle: handle({ breadcrumb: 'Access denied', title: 'Access denied' }),
            },
            {
              path: '*',
              element: <NotFoundPage />,
              handle: handle({ breadcrumb: 'Not found', title: 'Not found' }),
            },
          ],
        },
      ],
    },
  ];
}
