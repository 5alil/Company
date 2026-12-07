import { tokenStorage } from '@shared/auth/tokenStorage';
import { env } from '@shared/config/env';
import { NetworkError, toApiError } from './problemDetails';

/**
 * The single HTTP client. Every backend call goes through here (generated clients use it as
 * their orval mutator). Adds base URL, Authorization, correlation id, and turns failures into
 * typed errors. The only reader of tokenStorage outside app/auth.
 */

export const CORRELATION_HEADER = 'X-Correlation-Id';

type UnauthorizedListener = () => void;
const unauthorizedListeners = new Set<UnauthorizedListener>();

/** app/auth subscribes here to send the user back to login on 401. Returns an unsubscribe function. */
export function onUnauthorized(listener: UnauthorizedListener): () => void {
  unauthorizedListeners.add(listener);
  return () => unauthorizedListeners.delete(listener);
}

function newCorrelationId() {
  return crypto.randomUUID();
}

export interface HttpRequestOptions extends RequestInit {
  /** Skip the Authorization header (public endpoints). */
  anonymous?: boolean;
}

async function send(url: string, options: HttpRequestOptions = {}): Promise<Response> {
  const { anonymous, ...init } = options;
  const headers = new Headers(init.headers);
  const correlationId = headers.get(CORRELATION_HEADER) ?? newCorrelationId();
  headers.set(CORRELATION_HEADER, correlationId);
  headers.set('Accept', 'application/json, application/problem+json');
  if (init.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  if (!anonymous) {
    const token = await tokenStorage.get();
    if (token) headers.set('Authorization', `Bearer ${token.accessToken}`);
  }

  let response: Response;
  try {
    response = await fetch(url, { ...init, headers });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error;
    throw new NetworkError(error);
  }

  if (response.status === 401 && !anonymous) {
    await tokenStorage.clear();
    unauthorizedListeners.forEach((listener) => listener());
  }

  if (!response.ok) {
    throw await toApiError(response, response.headers.get(CORRELATION_HEADER) ?? correlationId);
  }
  return response;
}

async function readBody<T>(response: Response): Promise<T> {
  if (response.status === 204 || response.headers.get('content-length') === '0') return undefined as T;
  const contentType = response.headers.get('content-type') ?? '';
  return (contentType.includes('json') ? await response.json() : await response.text()) as T;
}

/** For calls outside the API gateway prefix (e.g. app/auth against /bff/auth). */
export async function httpRequestAbsolute<T>(url: string, options?: HttpRequestOptions): Promise<T> {
  return readBody<T>(await send(url, options));
}

/**
 * orval mutator. `path` is service-relative (e.g. `/sales/orders?page=1`); the API base URL is added here.
 */
export async function httpRequest<T>(path: string, options?: RequestInit): Promise<T> {
  return httpRequestAbsolute<T>(`${env.apiBaseUrl}${path}`, options);
}

export default httpRequest;
