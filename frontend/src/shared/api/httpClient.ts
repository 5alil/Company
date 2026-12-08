import { tokenStorage } from '@shared/auth/tokenStorage';
import { env } from '@shared/config/env';
import { NetworkError, toApiError } from './problemDetails';

/**
 * The single HTTP client. Every backend call goes through here (generated clients use it as
 * their orval mutator). Adds base URL, Authorization, correlation id, and turns failures into
 * typed errors. The only reader of tokenStorage outside app/auth.
 *
 * Silent refresh: when the access token is missing or about to expire, or the first answer is 401,
 * the session refresher registered by app/auth (POST /bff/auth/refresh) runs once and the request
 * is sent (again) with the new token. Only one refresh runs at a time: Web.Bff and Identity treat
 * a second use of the same refresh token as theft and end the session.
 */

export const CORRELATION_HEADER = 'X-Correlation-Id';

type UnauthorizedListener = () => void;
const unauthorizedListeners = new Set<UnauthorizedListener>();

/** app/auth subscribes here to send the user back to login on 401. Returns an unsubscribe function. */
export function onUnauthorized(listener: UnauthorizedListener): () => void {
  unauthorizedListeners.add(listener);
  return () => unauthorizedListeners.delete(listener);
}

type ForbiddenListener = () => void;
const forbiddenListeners = new Set<ForbiddenListener>();

/**
 * app/auth subscribes here to re-read the user's permissions on 403: a role taken away by an administrator reaches the
 * services within about a second, and the screens follow on the next refused call. Returns an unsubscribe function.
 */
export function onForbidden(listener: ForbiddenListener): () => void {
  forbiddenListeners.add(listener);
  return () => forbiddenListeners.delete(listener);
}

/** Gets a new access token and saves it in tokenStorage. Resolves false when the session is over. */
export type SessionRefresher = () => Promise<boolean>;

let sessionRefresher: SessionRefresher | null = null;
let refreshInFlight: Promise<boolean> | null = null;

/** app/auth registers how to refresh the session (it owns the /bff/auth contract). Returns an unregister function. */
export function setSessionRefresher(refresher: SessionRefresher): () => void {
  sessionRefresher = refresher;
  return () => {
    if (sessionRefresher === refresher) sessionRefresher = null;
  };
}

/** Single-flight: callers that arrive while a refresh runs share its result. */
export function refreshSession(): Promise<boolean> {
  if (!sessionRefresher) return Promise.resolve(false);
  refreshInFlight ??= sessionRefresher()
    .catch(() => false)
    .finally(() => {
      refreshInFlight = null;
    });
  return refreshInFlight;
}

function newCorrelationId() {
  return crypto.randomUUID();
}

export interface HttpRequestOptions extends RequestInit {
  /** Skip the Authorization header (public endpoints). */
  anonymous?: boolean;
}

async function accessToken(): Promise<string | null> {
  // tokenStorage.get() returns null for a token that expires within 30 s: refresh before it does.
  const token = (await tokenStorage.get()) ?? ((await refreshSession()) ? await tokenStorage.get() : null);
  return token?.accessToken ?? null;
}

async function send(url: string, options: HttpRequestOptions = {}, isRetry = false): Promise<Response> {
  const { anonymous, ...init } = options;
  const headers = new Headers(init.headers);
  const correlationId = headers.get(CORRELATION_HEADER) ?? newCorrelationId();
  headers.set(CORRELATION_HEADER, correlationId);
  headers.set('Accept', 'application/json, application/problem+json');
  if (init.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const token = anonymous ? null : await accessToken();
  if (token) headers.set('Authorization', `Bearer ${token}`);

  let response: Response;
  try {
    response = await fetch(url, { ...init, headers });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error;
    throw new NetworkError(error);
  }

  if (response.status === 401 && !anonymous) {
    // First 401: the token may have been revoked or expired on the way. Refresh once and retry once.
    if (!isRetry) {
      await tokenStorage.clear();
      if (await refreshSession()) {
        const retryHeaders = new Headers(init.headers);
        retryHeaders.set(CORRELATION_HEADER, correlationId);
        return send(url, { ...options, headers: retryHeaders }, true);
      }
    }
    await tokenStorage.clear();
    unauthorizedListeners.forEach((listener) => listener());
  }

  if (response.status === 403 && !anonymous) forbiddenListeners.forEach((listener) => listener());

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
