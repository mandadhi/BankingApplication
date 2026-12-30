import { ApiError } from '../http/ApiError';
import { notifications } from '../notifications/notificationStore';

/**
 * Last-resort handler for uncaught errors. Failed API calls are already reported by the API client; anything
 * else is a client defect and gets a generic message. Details go to the console only.
 */
export function reportUnexpectedError(error: unknown): void {
  if (error instanceof ApiError) {
    return;
  }
  console.error(error);
  notifications.error('An unexpected error occurred in the application.');
}

export function installGlobalErrorListeners(target: Window = window): () => void {
  const onError = (event: ErrorEvent) => reportUnexpectedError(event.error ?? event.message);
  const onRejection = (event: PromiseRejectionEvent) => reportUnexpectedError(event.reason);
  target.addEventListener('error', onError);
  target.addEventListener('unhandledrejection', onRejection);
  return () => {
    target.removeEventListener('error', onError);
    target.removeEventListener('unhandledrejection', onRejection);
  };
}
