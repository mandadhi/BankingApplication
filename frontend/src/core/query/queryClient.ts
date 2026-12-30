import { QueryClient } from '@tanstack/react-query';
import { authStore } from '../auth/authStore';
import { notifications } from '../notifications/notificationStore';

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // Errors are shown with a "Try again" action instead of silent retries.
      retry: false,
      refetchOnWindowFocus: false,
    },
  },
});

// Signing out drops every cached response and notification so nothing of the previous user remains in memory.
authStore.subscribe(() => {
  if (authStore.getToken() === null) {
    queryClient.clear();
    notifications.clearHistory();
  }
});
