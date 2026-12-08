import { render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { I18nextProvider } from 'react-i18next';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { AuthContext, type AuthContextValue } from '@app/auth/useAuth';
import { ApiError, NetworkError } from '@shared/api/problemDetails';
import { resetClientErrors } from '@shared/errors/clientErrors';
import { i18n } from '@shared/i18n/config';
import { server } from '@test/setup';
import { AppErrorBoundary } from './AppErrorBoundary';

vi.mock('@shared/auth/tokenStorage', () => ({
  tokenStorage: {
    get: vi.fn(() => Promise.resolve({ accessToken: 'good', expiresAt: Date.now() + 15 * 60_000 })),
    save: vi.fn(() => Promise.resolve()),
    clear: vi.fn(() => Promise.resolve()),
  },
}));

const traceId = '4bf92f3577b34da6a3ce929d0e0e4736';
const ERROR_ID = /^[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$/;

/** A route whose loader fails with `error`, under the app's error boundary, with a signed-in user or none. */
function renderFailingRoute(error: unknown, { signedIn = false } = {}) {
  const router = createMemoryRouter([
    {
      path: '/',
      element: <p>page</p>,
      errorElement: <AppErrorBoundary />,
      loader: () => {
        throw error;
      },
    },
  ]);
  const auth = { status: signedIn ? 'authenticated' : 'anonymous' } as AuthContextValue;
  render(
    <I18nextProvider i18n={i18n}>
      <AuthContext value={auth}>
        <RouterProvider router={router} />
      </AuthContext>
    </I18nextProvider>,
  );
}

/** What reaches POST /bff/client-errors. */
function captureReports() {
  const reports: Array<Record<string, unknown>> = [];
  server.use(
    http.post('/bff/client-errors', async ({ request }) => {
      reports.push((await request.json()) as Record<string, unknown>);
      return new HttpResponse(null, { status: 202 });
    }),
  );
  return reports;
}

const settle = () => new Promise((resolve) => setTimeout(resolve, 50));

describe('AppErrorBoundary', () => {
  beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));
  afterEach(() => {
    vi.restoreAllMocks();
    resetClientErrors();
  });

  it('shows the error reference of a server failure with a copy button', async () => {
    renderFailingRoute(new ApiError(500, { status: 500, errorId: '7K3Q-9XMA', traceId }, null));

    expect(await screen.findByText('Something went wrong')).toBeInTheDocument();
    expect(screen.getByText('7K3Q-9XMA')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Copy the reference number' })).toBeInTheDocument();
    // The error id, not the trace id.
    expect(screen.queryByText(traceId)).not.toBeInTheDocument();
  });

  it('shows no reference for a network error', async () => {
    renderFailingRoute(new NetworkError(new TypeError('Failed to fetch'), traceId));

    expect(await screen.findByText('Cannot reach the server. Check your connection.')).toBeInTheDocument();
    expect(screen.queryByText('Reference number:')).not.toBeInTheDocument();
  });

  it('shows no reference for a client error', async () => {
    renderFailingRoute(new ApiError(409, { status: 409, traceId }, null));

    expect(await screen.findByText('Something went wrong')).toBeInTheDocument();
    expect(screen.queryByText('Reference number:')).not.toBeInTheDocument();
  });

  it('shows the not found page for a 404', async () => {
    renderFailingRoute(new ApiError(404, { status: 404, traceId }, null));
    expect(await screen.findByText('Page not found')).toBeInTheDocument();
  });

  it('reports a render error of a signed-in user and shows the browser-made reference', async () => {
    const reports = captureReports();
    renderFailingRoute(new TypeError("Cannot read properties of undefined (reading 'name')"), { signedIn: true });

    expect(await screen.findByText('Something went wrong')).toBeInTheDocument();
    const reference = screen.getByText(ERROR_ID);
    expect(screen.getByRole('button', { name: 'Copy the reference number' })).toBeInTheDocument();
    await settle();
    // Once, although the error page rendered more than once.
    expect(reports).toHaveLength(1);
    expect(reports[0]).toMatchObject({ errorId: reference.textContent, kind: 'render', type: 'TypeError' });
  });

  it('shows no reference and sends nothing for a render error when nobody is signed in', async () => {
    const reports = captureReports();
    renderFailingRoute(new TypeError('signed out'));

    expect(await screen.findByText('Something went wrong')).toBeInTheDocument();
    expect(screen.queryByText('Reference number:')).not.toBeInTheDocument();
    await settle();
    expect(reports).toHaveLength(0);
  });

  it('does not report a server failure again: the server logged it under its own reference', async () => {
    const reports = captureReports();
    renderFailingRoute(new ApiError(500, { status: 500, errorId: '7K3Q-9XMA', traceId }, null), { signedIn: true });

    expect(await screen.findByText('7K3Q-9XMA')).toBeInTheDocument();
    await settle();
    expect(reports).toHaveLength(0);
  });

  it('offers a reload when a code chunk could not be loaded, and reports it as a chunk load', async () => {
    const reports = captureReports();
    renderFailingRoute(new TypeError('Failed to fetch dynamically imported module: http://localhost:5173/assets/CustomersPage-3f9a.js'), {
      signedIn: true,
    });

    expect(await screen.findByText('A new version of the app is available. Reload the page to continue.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Reload' })).toBeInTheDocument();
    expect(screen.getByText(ERROR_ID)).toBeInTheDocument();
    await settle();
    expect(reports[0]).toMatchObject({ kind: 'chunk-load' });
  });
});
