import type { ApiError } from './ApiError';

/**
 * The message to show globally for a failed request, or null when the caller renders the error inline.
 * 401 ends the session instead (handled by the client); 400/404/409/422 belong to the screen that made the call.
 */
export function globalErrorMessage(error: ApiError): string | null {
  if (error.status === 403) {
    return 'You do not have permission to perform this action.';
  }
  if (error.status === 429) {
    return 'Too many requests. Please wait a moment and try again.';
  }
  if (error.status === 0) {
    return 'The service is unreachable.';
  }
  if (error.status >= 500) {
    return `Something went wrong. Reference: ${error.correlationId ?? 'n/a'}`;
  }
  return null;
}
