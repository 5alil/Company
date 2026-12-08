/** RFC 7807 problem returned by the backend (ASP.NET Core ProblemDetails / ValidationProblemDetails). */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
  /** Error codes (`Account.LockedOut`, ...), as BB.Web and Identity add them. */
  codes?: string[];
  /** Other extension members (e.g. `lockedUntilUtc`). */
  [extension: string]: unknown;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails;
  readonly correlationId: string | null;

  constructor(status: number, problem: ProblemDetails, correlationId: string | null) {
    super(problem.title ?? problem.detail ?? `Request failed with status ${status}`);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
    this.correlationId = correlationId;
  }

  get isUnauthorized() {
    return this.status === 401;
  }

  get isForbidden() {
    return this.status === 403;
  }

  get isNotFound() {
    return this.status === 404;
  }

  /** Field errors keyed by camelCase field name, ready for react-hook-form `setError`. */
  get fieldErrors(): Record<string, string> {
    const result: Record<string, string> = {};
    for (const [field, messages] of Object.entries(this.problem.errors ?? {})) {
      const name = field.charAt(0).toLowerCase() + field.slice(1);
      if (messages[0]) result[name] = messages[0];
    }
    return result;
  }
}

/** Network failure, CORS, or the request never got a response. */
export class NetworkError extends Error {
  constructor(cause: unknown) {
    super('Network request failed', { cause });
    this.name = 'NetworkError';
  }
}

export const isApiError = (error: unknown): error is ApiError => error instanceof ApiError;

export async function toApiError(response: Response, correlationId: string | null): Promise<ApiError> {
  let problem: ProblemDetails = { status: response.status, title: response.statusText || undefined };
  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('json')) {
    try {
      problem = { ...problem, ...((await response.json()) as ProblemDetails) };
    } catch {
      // Body was not valid JSON; keep the status-only problem.
    }
  }
  return new ApiError(response.status, problem, correlationId);
}

/** Known error code → the form field it belongs to and the i18n key of its message. */
export type ErrorCodeMap = Readonly<Record<string, readonly [field: string, messageKey: string]>>;

/**
 * Field errors of a failed save, for react-hook-form: the server's messages keyed by camelCase field, where an error
 * code listed in `known` is replaced by its i18n key on its field (the server's text is English only). Undefined when
 * the error is not an API error. A message for no field is under the key ''.
 */
export function fieldErrorsFor(error: unknown, known: ErrorCodeMap): Record<string, string> | undefined {
  if (!isApiError(error)) return undefined;
  const result = { ...error.fieldErrors };
  for (const code of error.problem.codes ?? []) {
    const match = known[code];
    if (match) result[match[0]] = match[1];
  }
  return result;
}
