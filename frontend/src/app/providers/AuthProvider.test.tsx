import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { useAuth } from '@app/auth/useAuth';
import { server } from '@test/setup';
import { AuthProvider } from './AuthProvider';

// tokenStorage in memory instead of IndexedDB + localStorage (not available in jsdom).
interface StoredToken {
  accessToken: string;
  expiresAt: number;
}
let stored: StoredToken | null = null;
vi.mock('@shared/auth/tokenStorage', () => ({
  tokenStorage: {
    get: vi.fn(() => Promise.resolve(stored && stored.expiresAt - 30_000 > Date.now() ? stored : null)),
    save: vi.fn((token: StoredToken) => {
      stored = token;
      return Promise.resolve();
    }),
    clear: vi.fn(() => {
      stored = null;
      return Promise.resolve();
    }),
  },
}));

function StatusProbe() {
  const auth = useAuth();
  return (
    <>
      <p data-testid="status">{auth.status}</p>
      <button type="button" onClick={auth.retry}>
        retry
      </button>
    </>
  );
}

function renderProvider() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <StatusProbe />
      </AuthProvider>
    </QueryClientProvider>,
  );
}

/** /bff/auth/refresh answers `status` (503: Identity or the coordination store unavailable). */
function refreshAnswers(status: 200 | 401 | 503) {
  const calls = { count: 0 };
  server.use(
    http.post('/bff/auth/refresh', () => {
      calls.count += 1;
      if (status === 200) return HttpResponse.json({ accessToken: 'good', expiresIn: 900 });
      return HttpResponse.json({ status, title: status === 401 ? 'Session ended' : 'Sign-in service unavailable' }, { status });
    }),
    http.get('/bff/auth/me', ({ request }) =>
      request.headers.get('Authorization') === 'Bearer good'
        ? HttpResponse.json({ id: 'u1', name: 'Alice', email: 'alice@example.com', permissions: ['Sales.Customers.View'] })
        : HttpResponse.json({ status: 401, title: 'Unauthorized' }, { status: 401 }),
    ),
  );
  return calls;
}

describe('AuthProvider session restore', () => {
  afterEach(() => {
    stored = null;
  });

  it('shows "try again" instead of the sign-in when the refresh is temporarily unavailable (503), then continues the session', async () => {
    refreshAnswers(503);
    renderProvider();

    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('error'));

    refreshAnswers(200);
    fireEvent.click(screen.getByRole('button', { name: 'retry' }));
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('authenticated'));
  });

  it('signs out when the refresh says the session is over (401)', async () => {
    const calls = refreshAnswers(401);
    renderProvider();

    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('anonymous'));
    expect(calls.count).toBe(1);
  });
});
