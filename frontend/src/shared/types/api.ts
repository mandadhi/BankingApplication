/** RFC 9457 problem details as returned by the API. */
export interface ProblemDetails {
  readonly type?: string;
  readonly title: string;
  readonly status: number;
  readonly detail?: string;
  /** Stable, machine-readable error code (e.g. `account.customer_not_eligible`). */
  readonly code?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
  readonly correlationId?: string;
  readonly traceId?: string;
}

/** Standard paged list response. Pages start at 1. */
export interface PagedResult<T> {
  readonly items: readonly T[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}
