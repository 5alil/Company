import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, type RenderOptions } from '@testing-library/react';
import type { ReactElement } from 'react';
import { I18nextProvider } from 'react-i18next';
import { createMemoryRouter, RouterProvider, useLocation } from 'react-router';
import { PermissionsProvider } from '@shared/auth/permissions';
import { i18n } from '@shared/i18n/config';

interface RenderWithProvidersOptions extends Omit<RenderOptions, 'wrapper'> {
  /** URL the test starts at. */
  route?: string;
  /** Route pattern the UI is mounted on, for useParams (e.g. '/sales/orders/:orderId'). */
  path?: string;
  /** Permissions of the signed-in test user. */
  permissions?: string[];
}

/** Shows the current path so tests can assert navigation: `screen.getByTestId('location')`. */
function LocationDisplay() {
  const location = useLocation();
  return <div data-testid="location">{`${location.pathname}${location.search}`}</div>;
}

/** Renders a feature with everything it expects from app/: router, query client, i18n, permissions. */
export function renderWithProviders(ui: ReactElement, { route = '/', path = '/', permissions = [], ...options }: RenderWithProvidersOptions = {}) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, gcTime: Infinity }, mutations: { retry: false } },
  });
  const router = createMemoryRouter(
    [
      { path, element: ui },
      { path: '*', element: <LocationDisplay /> },
    ],
    { initialEntries: [route] },
  );

  const result = render(
    <I18nextProvider i18n={i18n}>
      <QueryClientProvider client={queryClient}>
        <PermissionsProvider permissions={permissions}>
          <RouterProvider router={router} />
        </PermissionsProvider>
      </QueryClientProvider>
    </I18nextProvider>,
    options,
  );

  return { ...result, router, queryClient };
}
