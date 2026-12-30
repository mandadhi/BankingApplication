import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { jsonResponse, mockFetch, renderRoutes } from '@/test/helpers';
import { authStore } from './authStore';
import { SignInPage } from './SignInPage';

const OPTIONS = {
  passwordSignInEnabled: true,
  selfSignupEnabled: true,
  passwordMinLength: 10,
  demoAccounts: [
    {
      email: 'priya.sharma@example.test',
      displayName: 'Priya Sharma',
      role: 'Customer',
      branchCode: null,
    },
    {
      email: 'jordan.lee@bank.example',
      displayName: 'Jordan Lee',
      role: 'Teller',
      branchCode: 'BR001',
    },
  ],
  demoPassword: 'Demo-Bank-2026',
};

describe('SignInPage', () => {
  beforeEach(() => authStore.signOut());

  it('fills the form from a demo account and shows sign-in errors from the API', async () => {
    const fetch = mockFetch((url) =>
      url.endsWith('auth/options')
        ? jsonResponse(OPTIONS)
        : jsonResponse(
            { title: 'Unauthorized', status: 401, code: 'auth.invalid_credentials' },
            401,
          ),
    );
    renderRoutes([{ path: '/sign-in', element: <SignInPage /> }], ['/sign-in']);

    await userEvent.click(await screen.findByText('Demo accounts'));
    await userEvent.click(screen.getByRole('button', { name: /Jordan Lee/ }));
    expect(screen.getByLabelText('Email')).toHaveValue('jordan.lee@bank.example');
    expect(screen.getByLabelText('Password')).toHaveValue('Demo-Bank-2026');
    expect(screen.getByRole('heading', { name: 'Teller' })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    expect(await screen.findByRole('alert')).toHaveTextContent(/email or password is not right/);
    const signInCall = fetch.mock.calls.find(([url]) => String(url).endsWith('auth/signin'));
    expect(JSON.parse(String(signInCall?.[1]?.body))).toEqual({
      email: 'jordan.lee@bank.example',
      password: 'Demo-Bank-2026',
    });
    expect(screen.getByRole('link', { name: 'Open an account' })).toHaveAttribute(
      'href',
      '/sign-up',
    );
  });

  it('hides the password form when the server switched it off', async () => {
    mockFetch(() => jsonResponse({ ...OPTIONS, passwordSignInEnabled: false, demoAccounts: [] }));
    renderRoutes([{ path: '/sign-in', element: <SignInPage /> }], ['/sign-in']);
    expect(await screen.findByText(/switched off on this server/)).toBeInTheDocument();
    expect(screen.queryByLabelText('Email')).toBeNull();
    expect(screen.getByLabelText('Access token')).toBeVisible();
  });
});
