import { ApiError } from './ApiError';

/** True when the server certainly refused, so nothing happened. Otherwise the outcome is unknown. */
export function isDefiniteRefusal(error: unknown): boolean {
  return (
    error instanceof ApiError &&
    error.status >= 400 &&
    error.status < 500 &&
    ![401, 408, 409, 429].includes(error.status)
  );
}
