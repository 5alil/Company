import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError, NetworkError } from '@shared/api/problemDetails';
import { i18n } from '@shared/i18n/config';
import { renderWithProviders } from '@test/render';
import { ErrorAlert } from '../ErrorAlert';
import { LoadError } from '../LoadError';
import { ErrorReference } from '.';

const traceId = '4bf92f3577b34da6a3ce929d0e0e4736';
const serverError = new ApiError(500, { title: 'An unexpected error occurred.', status: 500, errorId: '7K3Q-9XMA', traceId }, null);
const gatewayError = new ApiError(502, { title: 'The service could not be reached.', status: 502, errorId: 'X2M4-PQ7T', traceId }, null);

describe('ErrorReference', () => {
  it('shows the error id of a 5xx with a hint, and copies the id only', async () => {
    const user = userEvent.setup();
    renderWithProviders(<ErrorReference error={serverError} />);

    expect(screen.getByText('Reference number:')).toBeInTheDocument();
    const id = screen.getByText('7K3Q-9XMA');
    expect(id).toHaveAttribute('dir', 'ltr');
    expect(screen.getByText('Send this number to support so they can find what went wrong.')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Copy the reference number' }));

    expect(await navigator.clipboard.readText()).toBe('7K3Q-9XMA');
    expect(await screen.findByText('Copied')).toBeInTheDocument();
  });

  it('shows the proxy reference of a 502 from the gateway', () => {
    renderWithProviders(<ErrorReference error={gatewayError} />);
    expect(screen.getByText('X2M4-PQ7T')).toBeInTheDocument();
  });

  it('falls back to the trace id for a 5xx without an error id', () => {
    renderWithProviders(<ErrorReference error={new ApiError(503, { status: 503 }, traceId)} />);
    expect(screen.getByText(traceId)).toBeInTheDocument();
  });

  it.each([
    ['a validation error', new ApiError(400, { status: 400, traceId, errors: { Name: ['Required'] } }, null)],
    ['a not found', new ApiError(404, { status: 404, traceId }, null)],
    ['a conflict', new ApiError(409, { status: 409, traceId }, null)],
    ['a network error', new NetworkError(new TypeError('Failed to fetch'), traceId)],
    ['a render error', new Error('boom')],
    ['nothing', null],
  ])('renders nothing for %s', (_, error) => {
    const { container } = renderWithProviders(<ErrorReference error={error} />);
    expect(container.querySelector('bdi')).toBeNull();
    expect(screen.queryByRole('button', { name: 'Copy the reference number' })).not.toBeInTheDocument();
  });

  it('speaks Arabic', async () => {
    await i18n.changeLanguage('ar');
    try {
      renderWithProviders(<ErrorReference error={serverError} />);
      expect(screen.getByText('رقم المرجع:')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'نسخ رقم المرجع' })).toHaveTextContent('نسخ');
    } finally {
      await i18n.changeLanguage('en');
    }
  });
});

describe('ErrorAlert and LoadError', () => {
  it('a failed save with a 5xx shows the reference under the alert', () => {
    renderWithProviders(<ErrorAlert error={serverError} title="The customer could not be saved." />);
    const alert = screen.getByRole('alert');
    expect(alert).toHaveTextContent('The customer could not be saved.');
    expect(alert).toHaveTextContent('7K3Q-9XMA');
  });

  it('a failed save with a 4xx shows no reference', () => {
    renderWithProviders(<ErrorAlert error={new ApiError(409, { status: 409, traceId }, null)} title="Could not save." />);
    expect(screen.getByRole('alert')).not.toHaveTextContent('Reference number');
  });

  it('a failed page load with a 5xx shows the reference and a retry', async () => {
    const onRetry = vi.fn();
    const user = userEvent.setup();
    renderWithProviders(<LoadError error={gatewayError} title="Customers could not be loaded." onRetry={onRetry} />);

    expect(screen.getByRole('alert')).toHaveTextContent('X2M4-PQ7T');
    await user.click(screen.getByRole('button', { name: 'Try again' }));
    await waitFor(() => expect(onRetry).toHaveBeenCalledTimes(1));
  });

  it('a 403 load still says access denied, without a reference', () => {
    renderWithProviders(<LoadError error={new ApiError(403, { status: 403, traceId }, null)} title="Customers could not be loaded." />);
    expect(screen.getByText('Access denied')).toBeInTheDocument();
    expect(screen.queryByText('Reference number:')).not.toBeInTheDocument();
  });
});
