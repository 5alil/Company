import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { env } from '@shared/config/env';
import { i18n } from '@shared/i18n/config';
import { accessUser, catalog, userAccess } from '@test/fixtures/authz';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { UserPermissionsPage } from '.';

const base = `${env.apiBaseUrl}/authz`;
const permissions = ['Authorization.Roles.View', 'Authorization.Catalog.View'];

const demo = { id: 'r-demo', name: 'Sales viewer + Warehouse manager' };
const keeper = { id: 'r-keeper', name: 'Warehouse keeper' };
const ahmed = userAccess({
  roles: [
    { id: demo.id, name: demo.name, isSystem: false, assignedBy: null, assignedAtUtc: '2026-12-08T10:00:00Z' },
    { id: keeper.id, name: keeper.name, isSystem: false, assignedBy: null, assignedAtUtc: '2026-12-08T10:00:00Z' },
  ],
  effectivePermissions: [
    { code: 'Inventory.Warehouses.Manage', grantedBy: [demo, keeper] },
    { code: 'Inventory.Warehouses.View', grantedBy: [demo] },
    { code: 'Sales.Customers.View', grantedBy: [demo] },
  ],
});

function mockApi() {
  server.use(
    http.get(`${base}/catalog`, () => HttpResponse.json(catalog)),
    http.get(`${base}/users`, () => HttpResponse.json({ items: [accessUser({ roles: [demo] })], totalCount: 1, page: 1, pageSize: 10 })),
    http.get(`${base}/users/:id`, () => HttpResponse.json(ahmed)),
  );
}

describe('user-permissions', () => {
  afterEach(() => i18n.changeLanguage('en'));

  it('picks a user and shows their permissions per service with the granting roles', async () => {
    mockApi();
    const user = userEvent.setup();
    renderWithProviders(<UserPermissionsPage />, { permissions, route: '/p', path: '/p' });

    await user.click(await screen.findByRole('button', { name: 'Show permissions of Ahmed' }));

    const inventory = await screen.findByRole('region', { name: 'Inventory' });
    const manageRow = within(inventory).getByText('Inventory.Warehouses.Manage').closest('tr')!;
    expect(within(manageRow).getByText('Manage warehouses')).toBeInTheDocument();
    expect(within(manageRow).getByText(demo.name)).toBeInTheDocument();
    expect(within(manageRow).getByText(keeper.name)).toBeInTheDocument();
    const sales = screen.getByRole('region', { name: 'Sales' });
    expect(within(sales).getByText('View customers')).toBeInTheDocument();
    // Read-only: nothing to edit.
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
  });

  it('shows the codes alone without access to the catalog', async () => {
    mockApi();
    renderWithProviders(<UserPermissionsPage />, { permissions: ['Authorization.UserRoles.Manage'], route: '/p?userId=u-1', path: '/p' });

    expect(await screen.findByText('Sales.Customers.View')).toBeInTheDocument();
    expect(screen.queryByText('View customers')).not.toBeInTheDocument();
  });

  it('says when the user has no permission', async () => {
    server.use(http.get(`${base}/users/:id`, () => HttpResponse.json(userAccess({ isActive: false }))), http.get(`${base}/catalog`, () => HttpResponse.json(catalog)));
    renderWithProviders(<UserPermissionsPage />, { permissions, route: '/p?userId=u-1', path: '/p' });

    expect(await screen.findByText('This user has no permissions.')).toBeInTheDocument();
    expect(screen.getByText('No role')).toBeInTheDocument();
    expect(screen.getByText(/This user is disabled/)).toBeInTheDocument();
  });

  it('renders in Arabic', async () => {
    await i18n.changeLanguage('ar');
    mockApi();
    renderWithProviders(<UserPermissionsPage />, { permissions, route: '/p?userId=u-1', path: '/p' });

    const sales = await screen.findByRole('region', { name: 'المبيعات' });
    expect(within(sales).getByText('عرض العملاء')).toBeInTheDocument();
  });
});
