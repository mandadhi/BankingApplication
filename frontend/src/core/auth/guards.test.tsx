import { screen } from '@testing-library/react';
import { Outlet } from 'react-router';
import { jsonResponse, mockFetch, renderRoutes, validToken } from '@/test/helpers';
import { authStore } from './authStore';
import { RequireAuth } from './RequireAuth';
import { RequirePermission } from './RequirePermission';
import { safeReturnUrl } from './returnUrl';

const user = {
  subjectId: 'dev-teller',
  roles: ['Teller'],
  permissions: ['accounts.read'],
  scope: { isGlobal: false, customerId: null, branchCodes: ['BR001'] },
};

function renderGuarded(path: string) {
  return renderRoutes(
    [
      { path: '/sign-in', element: <p>sign-in page</p> },
      { path: '/forbidden', element: <p>forbidden page</p> },
      {
        path: '/',
        element: (
          <RequireAuth>
            <Outlet />
          </RequireAuth>
        ),
        children: [
          {
            path: 'accounts',
            element: <RequirePermission permission="accounts.read" />,
            children: [{ index: true, element: <p>accounts page</p> }],
          },
          {
            path: 'approvals',
            element: <RequirePermission permission="accounts.approve" />,
            children: [{ index: true, element: <p>approvals page</p> }],
          },
        ],
      },
    ],
    [path],
  );
}

describe('route guards', () => {
  it('redirects anonymous users to sign-in with a return URL', async () => {
    const { router } = renderGuarded('/accounts?page=2');
    expect(await screen.findByText('sign-in page')).toBeInTheDocument();
    expect(router.state.location.search).toBe(
      `?returnUrl=${encodeURIComponent('/accounts?page=2')}`,
    );
  });

  it('loads the server session before rendering, then allows a permitted feature', async () => {
    authStore.signInWithDevelopmentToken(validToken());
    const fetchMock = mockFetch(() => jsonResponse(user));
    renderGuarded('/accounts');

    expect(await screen.findByText('accounts page')).toBeInTheDocument();
    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/me');
  });

  it('signs out and redirects when the API rejects the session', async () => {
    authStore.signInWithDevelopmentToken(validToken());
    mockFetch(() => jsonResponse({ title: 'Unauthorized', status: 401 }, 401));
    renderGuarded('/accounts');

    expect(await screen.findByText('sign-in page')).toBeInTheDocument();
    expect(authStore.isAuthenticated()).toBe(false);
  });

  it('redirects to /forbidden when the permission is missing', async () => {
    authStore.signInWithDevelopmentToken(validToken());
    mockFetch(() => jsonResponse(user));
    renderGuarded('/approvals');
    expect(await screen.findByText('forbidden page')).toBeInTheDocument();
  });

  it('follows only in-app return URLs', () => {
    expect(safeReturnUrl('/accounts')).toBe('/accounts');
    expect(safeReturnUrl('//evil.example')).toBe('/');
    expect(safeReturnUrl('https://evil.example')).toBe('/');
    expect(safeReturnUrl(null)).toBe('/');
  });
});
