import { QueryClient } from '@tanstack/react-query';
import { isApiError } from './problemDetails';

/** Do not retry what will fail the same way again (4xx). Retry network errors and 5xx twice. */
function shouldRetry(failureCount: number, error: unknown) {
  if (isApiError(error) && error.status >= 400 && error.status < 500) return false;
  return failureCount < 2;
}

/** How long fetched data counts as fresh, for every query not kept current by realtime. */
export const DEFAULT_STALE_TIME = 30_000;

/**
 * For a query whose realtime topic is subscribed (`useRealtimeTopic`): a change invalidates it at once, so it may stay
 * fresh longer. Applies only while the subscription is confirmed; otherwise the query falls back to its usual value.
 */
export const REALTIME_STALE_TIME = 5 * 60_000;

export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: DEFAULT_STALE_TIME,
        gcTime: 5 * 60_000,
        retry: shouldRetry,
        refetchOnWindowFocus: false,
      },
      mutations: {
        retry: false,
      },
    },
  });
}
