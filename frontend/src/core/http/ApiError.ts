/** Typed error for every failed API call. `status` is 0 when the service could not be reached. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly title: string,
    readonly detail: string | null,
    readonly code: string | null,
    readonly fieldErrors: Readonly<Record<string, readonly string[]>>,
    readonly correlationId: string | null,
  ) {
    super(detail ?? title);
    this.name = 'ApiError';
  }
}
