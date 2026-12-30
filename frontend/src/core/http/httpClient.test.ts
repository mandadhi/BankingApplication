import { jsonResponse, mockFetch } from '@/test/helpers';
import { ApiError } from './ApiError';
import { globalErrorMessage } from './errorNotifications';
import { createHttpClient } from './httpClient';

describe('httpClient', () => {
  const onUnauthorized = vi.fn();
  const onError = vi.fn();
  const client = createHttpClient({
    apiBaseUrl: '/api/v1',
    getToken: () => 'token-123',
    onUnauthorized,
    onError,
  });

  beforeEach(() => {
    onUnauthorized.mockClear();
    onError.mockClear();
  });

  const headerOf = (fetchMock: ReturnType<typeof mockFetch>, name: string) =>
    new Headers(fetchMock.mock.calls[0][1]?.headers).get(name);

  it('resolves relative paths against the API and adds the bearer token', async () => {
    const fetchMock = mockFetch(() => jsonResponse({ ok: true }));
    await client.get('accounts', { params: { status: 'Active', branchCode: null } });

    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/accounts?status=Active');
    expect(headerOf(fetchMock, 'Authorization')).toBe('Bearer token-123');
  });

  it('never sends the token to other origins', async () => {
    const fetchMock = mockFetch(() => jsonResponse({}));
    await client.get('https://example.com/data');
    expect(headerOf(fetchMock, 'Authorization')).toBeNull();
  });

  it('sends form data as it is, and reads files', async () => {
    const fetchMock = mockFetch(() => new Response('file'));
    const body = new FormData();
    expect(await (await client.getBlob('documents/1')).text()).toBe('file');

    fetchMock.mockClear();
    fetchMock.mockResolvedValueOnce(jsonResponse({}));
    await client.post('documents', { body });
    expect(fetchMock.mock.calls[0][1]?.body).toBe(body);
    expect(headerOf(fetchMock, 'Content-Type')).toBeNull();
  });

  it('maps problem details to ApiError and ends the session on 401', async () => {
    mockFetch(() =>
      jsonResponse(
        { title: 'Unauthorized', status: 401, code: 'unauthorized', correlationId: 'abc12345' },
        401,
      ),
    );

    const error = await client.get('accounts').catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).correlationId).toBe('abc12345');
    expect(onUnauthorized).toHaveBeenCalled();
  });

  it('reports server errors with the correlation id from the header', async () => {
    mockFetch(
      () => new Response('oops', { status: 500, headers: { 'X-Correlation-ID': 'corr-0001' } }),
    );

    await client.get('accounts').catch(() => undefined);
    const reported = onError.mock.calls[0][0] as ApiError;
    expect(globalErrorMessage(reported)).toContain('corr-0001');
    expect(onUnauthorized).not.toHaveBeenCalled();
  });

  it('turns network failures into status 0', async () => {
    mockFetch(() => Promise.reject(new TypeError('Failed to fetch')));
    const error = (await client.get('accounts').catch((e: unknown) => e)) as ApiError;
    expect(error.status).toBe(0);
    expect(globalErrorMessage(error)).toBe('The service is unreachable.');
  });

  it('leaves validation errors to the calling screen', () => {
    expect(globalErrorMessage(new ApiError(422, 'Invalid', null, null, {}, null))).toBeNull();
  });
});
