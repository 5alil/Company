import { http, HttpResponse } from 'msw';
import { httpRequest, TRACEPARENT_HEADER } from '@shared/api/httpClient';
import { ApiError, NetworkError } from '@shared/api/problemDetails';
import { server } from '@test/setup';
import {
  browserErrorId,
  classifyClientError,
  installClientErrorListeners,
  MAX_REPORTS_PER_PAGE,
  newErrorId,
  reportClientError,
  resetClientErrors,
  routePattern,
  setClientErrorRoute,
  setClientErrorSession,
} from './clientErrors';

// tokenStorage in memory instead of IndexedDB + localStorage (not available in jsdom).
let accessToken: string | null = 'good';
vi.mock('@shared/auth/tokenStorage', () => ({
  tokenStorage: {
    get: vi.fn(() => Promise.resolve(accessToken ? { accessToken, expiresAt: Date.now() + 15 * 60_000 } : null)),
    save: vi.fn(() => Promise.resolve()),
    clear: vi.fn(() => Promise.resolve()),
  },
}));

const ERROR_ID = /^[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$/;

interface Report {
  body: Record<string, unknown>;
  authorization: string | null;
  traceparent: string | null;
}

/** Captures what reaches POST /bff/client-errors; answers `status`. */
function captureReports(status = 202) {
  const reports: Report[] = [];
  server.use(
    http.post('/bff/client-errors', async ({ request }) => {
      reports.push({
        body: (await request.json()) as Record<string, unknown>,
        authorization: request.headers.get('Authorization'),
        traceparent: request.headers.get(TRACEPARENT_HEADER),
      });
      return new HttpResponse(null, { status });
    }),
  );
  return reports;
}

/** Lets pending sends reach the mock server. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 50));

/** An error thrown from our own code (same origin as the page). */
function ownError(message: string, Type: ErrorConstructor = TypeError): Error {
  const error = new Type(message);
  error.stack = `${error.name}: ${message}\n    at CustomerCard (${window.location.origin}/assets/index-3f9a.js:1:20412)`;
  return error;
}

describe('clientErrors', () => {
  beforeEach(() => {
    accessToken = 'good';
    setClientErrorSession(true);
  });
  afterEach(() => resetClientErrors());

  it('makes error ids like the server: XXXX-XXXX in Crockford base32', () => {
    const ids = new Set(Array.from({ length: 200 }, newErrorId));
    for (const id of ids) expect(id).toMatch(ERROR_ID);
    expect(ids.size).toBe(200);
  });

  it('builds the route pattern from the matched routes', () => {
    expect(routePattern(['/', undefined, 'sales', 'customers', ':id'])).toBe('/sales/customers/:id');
    expect(routePattern(['/', undefined])).toBe('/');
    expect(routePattern([])).toBeNull();
  });

  describe('classification', () => {
    it('ignores API errors, network errors and cancelled requests: the server logged them, or there is nothing to log', () => {
      expect(classifyClientError(new ApiError(500, { status: 500, errorId: '7K3Q-9XMA' }, null), 'render')).toBeNull();
      expect(classifyClientError(new ApiError(400, { status: 400 }, null), 'promise')).toBeNull();
      expect(classifyClientError(new NetworkError(new TypeError('Failed to fetch')), 'promise')).toBeNull();
      expect(classifyClientError(new DOMException('The operation was aborted.', 'AbortError'), 'promise')).toBeNull();
    });

    it('ignores errors of other origins (browser extensions) and ResizeObserver noise', () => {
      const extension = new TypeError('x is undefined');
      extension.stack = 'TypeError: x is undefined\n    at chrome-extension://abcdefgh/content.js:10:5';
      const otherSite = new Error('boom');
      otherSite.stack = 'Error: boom\n    at https://cdn.example.com/widget.js:1:1';

      expect(classifyClientError(extension, 'uncaught')).toBeNull();
      expect(classifyClientError(otherSite, 'uncaught')).toBeNull();
      expect(classifyClientError(new Error('ResizeObserver loop completed with undelivered notifications.'), 'uncaught')).toBeNull();
    });

    it('recognises failed chunk loads in every browser', () => {
      for (const message of [
        'Failed to fetch dynamically imported module: http://localhost:5173/assets/CustomersPage-3f9a.js',
        'error loading dynamically imported module: http://localhost:5173/assets/CustomersPage-3f9a.js',
        'Importing a module script failed.',
      ]) {
        expect(classifyClientError(new TypeError(message), 'render')).toBe('chunk-load');
      }
    });

    it('keeps the kind of our own errors', () => {
      expect(classifyClientError(ownError('a is undefined'), 'render')).toBe('render');
      expect(classifyClientError(new Error('no stack frame'), 'promise')).toBe('promise');
      expect(classifyClientError('a thrown string', 'uncaught')).toBe('uncaught');
    });
  });

  it('sends a signed-in error with the token, a traceparent and the plan fields, and returns its id', async () => {
    const reports = captureReports();
    setClientErrorRoute(() => '/sales/customers/:id');
    window.history.pushState({}, '', '/sales/customers/3f2a?search=secret-value#section');

    const id = reportClientError(ownError("Cannot read properties of undefined (reading 'name')"), 'render');
    await settle();

    expect(id).toMatch(ERROR_ID);
    expect(reports).toHaveLength(1);
    const { body, authorization, traceparent } = reports[0]!;
    expect(authorization).toBe('Bearer good');
    expect(traceparent).toMatch(/^00-[0-9a-f]{32}-[0-9a-f]{16}-01$/);
    expect(body).toMatchObject({
      errorId: id,
      kind: 'render',
      type: 'TypeError',
      message: "Cannot read properties of undefined (reading 'name')",
      path: '/sales/customers/3f2a',
      route: '/sales/customers/:id',
      appVersion: expect.stringMatching(/^\d+\.\d+\.\d+/),
    });
    expect(body.stack).toContain('CustomerCard');
    expect(new Date(body.occurredAt as string).getTime()).toBeGreaterThan(Date.now() - 60_000);
    // Never the query string or the hash.
    expect(JSON.stringify(body)).not.toContain('secret-value');
    expect(JSON.stringify(body)).not.toContain('section');
    window.history.pushState({}, '', '/');
  });

  it('carries the trace id of the last API call, so support can open its request story', async () => {
    const reports = captureReports();
    let sentTrace = '';
    server.use(
      http.get('/api/ping', ({ request }) => {
        sentTrace = request.headers.get(TRACEPARENT_HEADER)!.split('-')[1]!;
        return HttpResponse.json({ ok: true });
      }),
    );
    await httpRequest('/ping');

    reportClientError(ownError('after the call'), 'uncaught');
    await settle();

    expect(reports[0]!.body.lastTraceId).toBe(sentTrace);
  });

  it('sends nothing while signed out, and shows no reference', async () => {
    const reports = captureReports();
    setClientErrorSession(false);
    const error = ownError('signed out');

    expect(reportClientError(error, 'render')).toBeNull();
    await settle();

    expect(reports).toHaveLength(0);
    expect(browserErrorId(error)).toBeNull();
  });

  it('sends nothing when the session has no access token any more', async () => {
    const reports = captureReports();
    accessToken = null;

    reportClientError(ownError('token gone'), 'uncaught');
    await settle();

    expect(reports).toHaveLength(0);
  });

  it('reports the same error once per page load and keeps its id', async () => {
    const reports = captureReports();
    const error = ownError('same error');

    const first = reportClientError(error, 'render');
    const again = reportClientError(error, 'render');
    // Another object with the same message and first frame (an error page rendered twice, a handler run twice).
    const sameAgain = reportClientError(ownError('same error'), 'uncaught');
    await settle();

    expect(again).toBe(first);
    expect(sameAgain).toBe(first);
    expect(browserErrorId(error)).toBe(first);
    expect(reports).toHaveLength(1);
  });

  it(`sends at most ${MAX_REPORTS_PER_PAGE} reports per page load`, async () => {
    const reports = captureReports();

    const ids = Array.from({ length: MAX_REPORTS_PER_PAGE + 3 }, (_, i) => reportClientError(ownError(`error ${i}`), 'uncaught'));
    await settle();

    expect(reports).toHaveLength(MAX_REPORTS_PER_PAGE);
    expect(ids.slice(0, MAX_REPORTS_PER_PAGE).every((id) => id !== null)).toBe(true);
    expect(ids.slice(MAX_REPORTS_PER_PAGE)).toEqual([null, null, null]);
  });

  it.each([
    ['refused', 500],
    ['rate limited', 429],
  ])('drops a %s report: not retried and not reported as an error of its own', async (_, status) => {
    const reports = captureReports(status);
    const remove = installClientErrorListeners();

    // A rejected send would fail this test as an unhandled rejection, and would be reported through the listener.
    reportClientError(ownError('report fails'), 'uncaught');
    await settle();

    remove();
    expect(reports).toHaveLength(1);
  });

  it('drops a report that cannot reach the server', async () => {
    let attempts = 0;
    server.use(
      http.post('/bff/client-errors', () => {
        attempts += 1;
        return HttpResponse.error();
      }),
    );

    expect(reportClientError(ownError('network down'), 'uncaught')).toMatch(ERROR_ID);
    await settle();

    expect(attempts).toBe(1);
  });

  it('cuts a long stack so the report stays under 16 KB, also with non-Latin text', async () => {
    const reports = captureReports();
    const error = ownError('خطأ '.repeat(400));
    error.stack = `TypeError: x\n${'    at مكون (/assets/index.js:1:1)\n'.repeat(400)}`;

    reportClientError(error, 'render');
    await settle();

    const { body } = reports[0]!;
    expect((body.message as string).length).toBeLessThanOrEqual(1_000);
    expect(new TextEncoder().encode(JSON.stringify(body)).length).toBeLessThanOrEqual(16 * 1024);
  });

  describe('global listeners', () => {
    let remove: () => void;
    beforeEach(() => {
      remove = installClientErrorListeners();
    });
    afterEach(() => remove());

    it('reports an uncaught error of our code as "uncaught"', async () => {
      const reports = captureReports();

      window.dispatchEvent(new ErrorEvent('error', { error: ownError('handler failed'), message: 'handler failed', filename: `${window.location.origin}/assets/index.js` }));
      await settle();

      expect(reports).toHaveLength(1);
      expect(reports[0]!.body).toMatchObject({ kind: 'uncaught', message: 'handler failed' });
    });

    it('reports an unhandled rejection as "promise", but not a failed API call', async () => {
      const reports = captureReports();
      const dispatch = (reason: unknown) => {
        const event = new Event('unhandledrejection') as PromiseRejectionEvent;
        Object.assign(event, { reason, promise: Promise.resolve() });
        window.dispatchEvent(event);
      };

      dispatch(new ApiError(500, { status: 500, errorId: '7K3Q-9XMA' }, null));
      dispatch(new NetworkError(new TypeError('Failed to fetch')));
      dispatch(ownError('async bug'));
      await settle();

      expect(reports).toHaveLength(1);
      expect(reports[0]!.body).toMatchObject({ kind: 'promise', message: 'async bug' });
    });

    it('ignores errors of scripts of other origins', async () => {
      const reports = captureReports();

      window.dispatchEvent(new ErrorEvent('error', { message: 'Script error.' }));
      window.dispatchEvent(new ErrorEvent('error', { error: new Error('in extension'), message: 'in extension', filename: 'chrome-extension://abc/content.js' }));
      await settle();

      expect(reports).toHaveLength(0);
    });
  });
});
