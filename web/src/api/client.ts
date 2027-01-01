interface ApiErrorInit {
  code: string;
  status: number;
  retryable: boolean;
  message: string;
  fieldErrors?: Record<string, string[]>;
  extensions?: Record<string, unknown>;
}

export class ApiError extends Error {
  code: string;
  status: number;
  retryable: boolean;
  fieldErrors: Record<string, string[]>;
  extensions: Record<string, unknown>;

  constructor(init: ApiErrorInit) {
    super(init.message);
    this.name = 'ApiError';
    this.code = init.code;
    this.status = init.status;
    this.retryable = init.retryable;
    this.fieldErrors = init.fieldErrors ?? {};
    this.extensions = init.extensions ?? {};
  }
}

// A missing resource stays missing: asking again cannot help.
export function isNotFound(error: unknown): error is ApiError {
  return error instanceof ApiError && error.status === 404;
}

// A 401 from these two is an answer (wrong password, not signed in), not a lost session.
const PATHS_EXPECTING_401 = new Set(['/api/auth/login', '/api/auth/me']);

// Without an end, a server that never answers would keep buttons locked and spinners turning.
export const REQUEST_TIMEOUT_MS = 15_000;

let unauthorizedHandler: () => void = () => {};

export function setUnauthorizedHandler(fn: () => void): void {
  unauthorizedHandler = fn;
}

export async function apiFetch<T>(
  path: string,
  opts: { method?: string; body?: unknown; signal?: AbortSignal } = {},
): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (opts.body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  // One signal for both ends of the wait: the caller cancelling and the time running out.
  const controller = new AbortController();
  let timedOut = false;
  const timer = setTimeout(() => {
    timedOut = true;
    controller.abort();
  }, REQUEST_TIMEOUT_MS);
  const forwardAbort = () => controller.abort();
  opts.signal?.addEventListener('abort', forwardAbort);
  if (opts.signal?.aborted) controller.abort();

  function readFailure(error: unknown): unknown {
    if (timedOut) return timeoutError();
    // A cancelled request is not a network failure.
    if (opts.signal?.aborted) return error;
    return networkError();
  }

  try {
    let response: Response;
    try {
      response = await fetch(path, {
        method: opts.method ?? 'GET',
        headers,
        body: opts.body === undefined ? undefined : JSON.stringify(opts.body),
        credentials: 'same-origin',
        signal: controller.signal,
      });
    } catch (error) {
      throw readFailure(error);
    }

    if (!response.ok) {
      if (response.status === 401 && !PATHS_EXPECTING_401.has(path.split('?')[0])) {
        unauthorizedHandler();
      }
      const error = await toApiError(response);
      // An error body cut off by the timeout would otherwise read as HTTP_ERROR.
      throw timedOut ? timeoutError() : error;
    }

    if (response.status === 204) {
      return undefined as T;
    }

    let text: string;
    try {
      text = await response.text();
    } catch (error) {
      throw readFailure(error);
    }

    try {
      return JSON.parse(text) as T;
    } catch {
      throw httpError(response.status);
    }
  } finally {
    clearTimeout(timer);
    opts.signal?.removeEventListener('abort', forwardAbort);
  }
}

function networkError(): ApiError {
  return new ApiError({ code: 'NETWORK_ERROR', status: 0, retryable: true, message: 'Network request failed' });
}

function timeoutError(): ApiError {
  return new ApiError({ code: 'TIMEOUT', status: 0, retryable: true, message: 'Request timed out' });
}

function httpError(status: number): ApiError {
  return new ApiError({ code: 'HTTP_ERROR', status, retryable: status >= 500, message: `HTTP ${status}` });
}

async function toApiError(response: Response): Promise<ApiError> {
  if (!response.headers.get('content-type')?.includes('json')) {
    return httpError(response.status);
  }

  let body: unknown;
  try {
    body = await response.json();
  } catch {
    return httpError(response.status);
  }

  if (!isRecord(body) || typeof body.code !== 'string') {
    return httpError(response.status);
  }

  const { code, retryable, errors, title, ...extensions } = body;
  // The HTTP status line is authoritative; keep the body's copy out of the extensions.
  delete extensions.status;

  return new ApiError({
    code,
    status: response.status,
    retryable: retryable === true,
    message: typeof title === 'string' ? title : `HTTP ${response.status}`,
    fieldErrors: toFieldErrors(errors),
    extensions,
  });
}

function toFieldErrors(errors: unknown): Record<string, string[]> {
  if (!isRecord(errors)) return {};

  return Object.fromEntries(
    Object.entries(errors)
      .filter((entry): entry is [string, string[]] => Array.isArray(entry[1]))
      .map(([key, messages]) => [key.charAt(0).toLowerCase() + key.slice(1), messages]),
  );
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
