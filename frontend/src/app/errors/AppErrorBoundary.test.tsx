import { render, screen } from '@testing-library/react';
import { I18nextProvider } from 'react-i18next';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { ApiError, NetworkError } from '@shared/api/problemDetails';
import { i18n } from '@shared/i18n/config';
import { AppErrorBoundary } from './AppErrorBoundary';

const traceId = '4bf92f3577b34da6a3ce929d0e0e4736';

/** A route whose loader fails with `error`, under the app's error boundary. */
function renderFailingRoute(error: unknown) {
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
  render(
    <I18nextProvider i18n={i18n}>
      <RouterProvider router={router} />
    </I18nextProvider>,
  );
}

describe('AppErrorBoundary', () => {
  beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));
  afterEach(() => vi.restoreAllMocks());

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
});
