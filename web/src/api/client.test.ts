import { ApiError, REQUEST_TIMEOUT_MS, apiFetch, setUnauthorizedHandler } from './client';

const fetchMock = vi.fn<typeof fetch>();

function problem(status: number, body: Record<string, unknown>): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });
}

async function failureOf(promise: Promise<unknown>): Promise<ApiError> {
  const error = await promise.then(
    () => {
      throw new Error('expected the request to fail');
    },
    (reason: unknown) => reason,
  );
  expect(error).toBeInstanceOf(ApiError);
  return error as ApiError;
}

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal('fetch', fetchMock);
  setUnauthorizedHandler(() => {});
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

// A fetch that only ends when its signal aborts, like a server that never answers.
function hangUntilAborted(_input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
  return new Promise((_resolve, reject) => {
    init?.signal?.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')));
  });
}

describe('apiFetch', () => {
  it('sends JSON with same-origin credentials and returns the parsed body', async () => {
    fetchMock.mockResolvedValue(new Response('{"id":"b1"}', { status: 201 }));

    await expect(apiFetch('/api/bookings', { method: 'POST', body: { showtimeId: 1 } })).resolves.toEqual({
      id: 'b1',
    });

    expect(fetchMock).toHaveBeenCalledWith('/api/bookings', {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: '{"showtimeId":1}',
      credentials: 'same-origin',
      // Always a signal of its own, so that the request can time out.
      signal: expect.any(AbortSignal),
    });
  });

  it('omits Content-Type without a body and resolves undefined on 204', async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));

    await expect(apiFetch('/api/auth/logout', { method: 'POST' })).resolves.toBeUndefined();

    expect(fetchMock.mock.calls[0][1]?.headers).toEqual({ Accept: 'application/json' });
  });

  it('maps a 409 ProblemDetails to ApiError with its extensions', async () => {
    fetchMock.mockResolvedValue(
      problem(409, {
        title: 'Seats are no longer available.',
        status: 409,
        code: 'SEAT_UNAVAILABLE',
        retryable: true,
        unavailableSeatIds: [3, 4],
      }),
    );

    const error = await failureOf(apiFetch('/api/bookings', { method: 'POST', body: {} }));

    expect(error).toMatchObject({
      code: 'SEAT_UNAVAILABLE',
      status: 409,
      retryable: true,
      message: 'Seats are no longer available.',
      fieldErrors: {},
    });
    expect(error.extensions.unavailableSeatIds).toEqual([3, 4]);
  });

  it('lower-cases the first letter of field error keys', async () => {
    fetchMock.mockResolvedValue(
      problem(400, { code: 'VALIDATION_FAILED', retryable: false, errors: { FullName: ['Required.'] } }),
    );

    const error = await failureOf(apiFetch('/api/auth/register', { method: 'POST', body: {} }));

    expect(error.fieldErrors).toEqual({ fullName: ['Required.'] });
  });

  it('turns a rejected fetch into NETWORK_ERROR', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

    const error = await failureOf(apiFetch('/api/movies'));

    expect(error).toMatchObject({ code: 'NETWORK_ERROR', status: 0, retryable: true });
  });

  it('passes a cancellation through instead of reporting a network error', async () => {
    const controller = new AbortController();
    controller.abort();
    const abort = new DOMException('Aborted', 'AbortError');
    fetchMock.mockRejectedValue(abort);

    await expect(apiFetch('/api/movies', { signal: controller.signal })).rejects.toBe(abort);
  });

  it.each([
    [500, true],
    [404, false],
  ])('reports HTTP_ERROR for a non-ProblemDetails %i body', async (status, retryable) => {
    fetchMock.mockResolvedValue(new Response('<html></html>', { status, headers: { 'Content-Type': 'text/html' } }));

    const error = await failureOf(apiFetch('/api/movies'));

    expect(error).toMatchObject({ code: 'HTTP_ERROR', status, retryable });
  });

  it('reports HTTP_ERROR for a success response that is not JSON', async () => {
    fetchMock.mockResolvedValue(new Response('<html></html>', { status: 200 }));

    const error = await failureOf(apiFetch('/api/movies'));

    expect(error).toMatchObject({ code: 'HTTP_ERROR', status: 200, retryable: false });
  });

  it('calls the unauthorized handler on a 401', async () => {
    const handler = vi.fn();
    setUnauthorizedHandler(handler);
    fetchMock.mockResolvedValue(problem(401, { code: 'UNAUTHORIZED', retryable: false }));

    await failureOf(apiFetch('/api/bookings/mine?page=1'));

    expect(handler).toHaveBeenCalledTimes(1);
  });

  it.each(['/api/auth/login', '/api/auth/me'])('does not call the unauthorized handler for %s', async (path) => {
    const handler = vi.fn();
    setUnauthorizedHandler(handler);
    fetchMock.mockResolvedValue(problem(401, { code: 'UNAUTHORIZED', retryable: false }));

    await failureOf(apiFetch(path));

    expect(handler).not.toHaveBeenCalled();
  });

  it('gives up after the timeout with a retryable TIMEOUT', async () => {
    vi.useFakeTimers();
    fetchMock.mockImplementation(hangUntilAborted);
    let settled = false;
    const result = failureOf(apiFetch('/api/bookings/b1/pay', { method: 'POST', body: {} })).finally(() => {
      settled = true;
    });

    await vi.advanceTimersByTimeAsync(REQUEST_TIMEOUT_MS - 1);
    expect(settled).toBe(false);
    await vi.advanceTimersByTimeAsync(1);

    expect(await result).toMatchObject({ code: 'TIMEOUT', status: 0, retryable: true });
    expect(REQUEST_TIMEOUT_MS).toBe(15_000);
  });

  it('passes the caller\'s cancellation through to fetch', async () => {
    fetchMock.mockImplementation(hangUntilAborted);
    const controller = new AbortController();
    const request = apiFetch('/api/movies', { signal: controller.signal });

    controller.abort();

    await expect(request).rejects.toMatchObject({ name: 'AbortError' });
    expect(fetchMock.mock.calls[0][1]?.signal?.aborted).toBe(true);
  });

  it('clears its timer once the response is read', async () => {
    vi.useFakeTimers();
    fetchMock.mockResolvedValue(new Response('{"id":1}', { status: 200 }));

    await apiFetch('/api/movies');

    expect(vi.getTimerCount()).toBe(0);
  });
});
