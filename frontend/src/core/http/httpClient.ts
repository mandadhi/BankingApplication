import type { ProblemDetails } from '@/shared/types/api';
import { buildQueryString, type QueryParams } from '@/shared/lib/queryString';
import { ApiError } from './ApiError';

export interface HttpClientOptions {
  /** Base URL of our own API. The bearer token is only ever sent to URLs under it. */
  readonly apiBaseUrl: string;
  readonly getToken: () => string | null;
  /** Called on 401: the session is over. */
  readonly onUnauthorized: () => void;
  /** Called for every failed request, after `onUnauthorized` (user-facing notifications). */
  readonly onError: (error: ApiError) => void;
  readonly fetch?: typeof fetch;
}

export interface RequestOptions {
  readonly params?: QueryParams;
  /** Sent as JSON, or as a file upload when it is `FormData`. */
  readonly body?: unknown;
  readonly signal?: AbortSignal;
  readonly headers?: Readonly<Record<string, string>>;
}

export interface HttpClient {
  get<T>(path: string, options?: RequestOptions): Promise<T>;
  post<T>(path: string, options?: RequestOptions): Promise<T>;
  put<T>(path: string, options?: RequestOptions): Promise<T>;
  delete<T>(path: string, options?: RequestOptions): Promise<T>;
  /** Reads a file. */
  getBlob(path: string, options?: RequestOptions): Promise<Blob>;
}

/**
 * Thin fetch wrapper. Relative paths (`accounts`) resolve against the API base URL; absolute ones
 * (`/health/live`, `https://…`) are used as-is. Failures always reject with an {@link ApiError}.
 */
export function createHttpClient(options: HttpClientOptions): HttpClient {
  const doFetch = options.fetch ?? ((input, init) => globalThis.fetch(input, init));

  async function fetchOk(
    method: string,
    path: string,
    request: RequestOptions = {},
  ): Promise<Response> {
    const url = resolveUrl(options.apiBaseUrl, path) + buildQueryString(request.params ?? {});
    const headers = new Headers({ Accept: 'application/json', ...request.headers });
    const token = options.getToken();
    if (token && isApiUrl(options.apiBaseUrl, url)) {
      headers.set('Authorization', `Bearer ${token}`);
    }
    let body: string | FormData | undefined;
    if (request.body instanceof FormData) {
      // The browser sets the content type itself: only it knows the multipart boundary.
      body = request.body;
    } else if (request.body !== undefined) {
      headers.set('Content-Type', 'application/json');
      body = JSON.stringify(request.body);
    }

    let response: Response;
    try {
      response = await doFetch(url, { method, headers, body, signal: request.signal });
    } catch (error) {
      if (error instanceof DOMException && error.name === 'AbortError') {
        throw error;
      }
      throw fail(new ApiError(0, 'Network error', null, null, {}, null));
    }

    if (!response.ok) {
      throw fail(await toApiError(response));
    }
    return response;
  }

  async function send<T>(method: string, path: string, options?: RequestOptions): Promise<T> {
    const response = await fetchOk(method, path, options);
    if (response.status === 204) {
      return undefined as T;
    }
    const text = await response.text();
    return (text ? JSON.parse(text) : undefined) as T;
  }

  function fail(error: ApiError): ApiError {
    if (error.status === 401) {
      options.onUnauthorized();
    }
    options.onError(error);
    return error;
  }

  return {
    get: (path, request) => send('GET', path, request),
    post: (path, request) => send('POST', path, request),
    put: (path, request) => send('PUT', path, request),
    delete: (path, request) => send('DELETE', path, request),
    getBlob: async (path, options) => (await fetchOk('GET', path, options)).blob(),
  };
}

export function resolveUrl(apiBaseUrl: string, path: string): string {
  if (/^https?:\/\//i.test(path) || path.startsWith('/')) {
    return path;
  }
  return `${apiBaseUrl.replace(/\/$/, '')}/${path}`;
}

function isApiUrl(apiBaseUrl: string, url: string): boolean {
  const base = apiBaseUrl.replace(/\/$/, '');
  return url === base || url.startsWith(`${base}/`) || url.startsWith(`${base}?`);
}

export async function toApiError(response: Response): Promise<ApiError> {
  let problem: Partial<ProblemDetails> = {};
  try {
    const parsed: unknown = await response.json();
    if (typeof parsed === 'object' && parsed !== null) {
      problem = parsed as Partial<ProblemDetails>;
    }
  } catch {
    // Not JSON: keep the status line only.
  }
  return new ApiError(
    response.status,
    problem.title ?? (response.statusText || 'Request failed'),
    problem.detail ?? null,
    problem.code ?? null,
    problem.errors ?? {},
    problem.correlationId ?? response.headers.get('X-Correlation-ID'),
  );
}
