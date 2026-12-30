import { authStore } from '../auth/authStore';
import { env } from '../config/env';
import { notifications } from '../notifications/notificationStore';
import { globalErrorMessage } from './errorNotifications';
import { createHttpClient } from './httpClient';

/** The application's API client. Feature modules call the API only through this instance. */
export const apiClient = createHttpClient({
  apiBaseUrl: env.apiBaseUrl,
  getToken: () => authStore.getToken(),
  // Signing out re-renders <RequireAuth>, which redirects to sign-in with a return URL.
  onUnauthorized: () => authStore.signOut(),
  onError: (error) => {
    const message = globalErrorMessage(error);
    if (message) {
      notifications.error(message);
    }
  },
});
