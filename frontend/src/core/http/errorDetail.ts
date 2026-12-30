import { ApiError } from './ApiError';

/** The message to show inline for a failed request: the API's problem `detail` (or first field error), else `fallback`. */
export function errorDetail(error: unknown, fallback: string): string {
  if (error instanceof ApiError) {
    const firstFieldError = Object.values(error.fieldErrors)[0]?.[0];
    return error.detail && error.code !== 'validation_failed'
      ? error.detail
      : (firstFieldError ?? error.detail ?? fallback);
  }
  return fallback;
}
