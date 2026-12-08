import { isApiError } from '@shared/api/problemDetails';

/**
 * The reference the user gives support for a failed call (docs/LOGGING-PLAN.md §6, §10): the server's error id
 * (`7K3Q-9XMA`) of a 5xx answer, or its trace id when a 5xx has no error id (should not happen). Null for 4xx
 * answers (the user already has a clear message), network errors (nothing was logged) and anything else.
 */
export function errorReference(error: unknown): string | null {
  if (!isApiError(error) || !error.isServerError) return null;
  return error.errorId ?? error.traceId;
}
