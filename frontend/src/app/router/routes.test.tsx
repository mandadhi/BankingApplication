import { screen, waitFor, within } from '@testing-library/react';
import { authStore } from '@/core/auth';
import { BANK_NAME } from '@/core/config';
import type { FeatureModule } from '@/core/modules';
import { jsonResponse, mockFetch, renderRoutes, validToken } from '@/test/helpers';
import { buildRoutes } from './routes';

const reports: FeatureModule = {
  id: 'reports',
  basePath: 'reports',
  breadcrumb: 'Reports',
  permission: 'reports.read',
  navigation: [
    { label: 'Reports', path: '/reports', icon: 'r', permission: 'reports.read', order: 1 },
  ],
  routes: [{ index: true, element: <p>reports home</p>, handle: { title: 'Reports' } }],
};
const audit: FeatureModule = {
  ...reports,
  id: 'audit',
  basePath: 'audit',
  breadcrumb: 'Audit',
  permission: 'audit.read',
  navigation: [{ label: 'Audit', path: '/audit', icon: 'x', permission: 'audit.read', order: 2 }],
  routes: [{ index: true, element: <p>audit home</p> }],
};

describe('app routes', () => {
  beforeEach(() => {
    authStore.signInWithDevelopmentToken(validToken());
    mockFetch(() =>
      jsonResponse({
        subjectId: 'dev-teller',
        roles: ['Teller'],
        permissions: ['reports.read'],
        scope: { isGlobal: false, customerId: null, branchCodes: [] },
      }),
    );
  });

  it('lands on the first module and composes shell, navigation, breadcrumbs and title from modules', async () => {
    renderRoutes(buildRoutes([reports, audit]), ['/']);

    expect(await screen.findByText('reports home')).toBeInTheDocument();
    const sidebar = screen.getByRole('complementary', { name: 'Primary' });
    expect(within(sidebar).getByRole('link', { name: /Reports/ })).toBeInTheDocument();
    expect(within(sidebar).queryByRole('link', { name: /Audit/ })).toBeNull();
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toHaveTextContent('Reports');
    await waitFor(() => expect(document.title).toBe(`Reports | ${BANK_NAME}`));
    expect(screen.getByText('dev-teller')).toBeInTheDocument();
  });

  it('lands each role on its own home: the first navigation entry it may see', async () => {
    const insights: FeatureModule = {
      ...reports,
      id: 'insights',
      basePath: 'insights',
      breadcrumb: '',
      permission: undefined,
      navigation: [
        { label: 'Insights', path: '/insights', icon: 'i', permission: 'insights.read', order: -1 },
      ],
      routes: [{ index: true, element: <p>insights home</p> }],
    };
    // The signed-in user only has reports.read, so the earlier, ungranted Insights entry is skipped.
    renderRoutes(buildRoutes([insights, reports]), ['/']);
    expect(await screen.findByText('reports home')).toBeInTheDocument();
    expect(screen.getAllByText('Teller').length).toBeGreaterThan(0);
  });

  it('shows not found for unknown paths', async () => {
    renderRoutes(buildRoutes([reports]), ['/nope']);
    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument();
  });

  it('shows the public landing page at / to signed-out visitors, and sign-in elsewhere', async () => {
    authStore.signOut();
    renderRoutes(buildRoutes([reports]), ['/']);
    expect(
      await screen.findByRole(
        'heading',
        { level: 1, name: 'A bank account you open online' },
        { timeout: 10_000 },
      ),
    ).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Open an account' })[0]).toHaveAttribute(
      'href',
      '/sign-up',
    );

    renderRoutes(buildRoutes([reports]), ['/reports']);
    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument();
  });
});
