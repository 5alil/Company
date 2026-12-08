import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { env } from '@shared/config/env';
import { i18n } from '@shared/i18n/config';
import { catalog } from '@test/fixtures/authz';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { PermissionsCatalogPage } from '.';

const url = `${env.apiBaseUrl}/authz/catalog`;
const permissions = ['Authorization.Catalog.View'];

describe('permissions-catalog', () => {
  afterEach(() => i18n.changeLanguage('en'));

  it('shows every service with its permissions, deprecated ones marked', async () => {
    server.use(http.get(url, () => HttpResponse.json(catalog)));
    renderWithProviders(<PermissionsCatalogPage />, { permissions });

    expect(screen.getByRole('heading', { level: 1, name: 'Permission catalog' })).toBeInTheDocument();
    const sales = await screen.findByRole('region', { name: 'Sales' });
    expect(within(sales).getByText('3 permissions')).toBeInTheDocument();
    expect(within(sales).getByText(/Last manifest/)).toBeInTheDocument();
    const exportRow = within(sales).getByText('Sales.Customers.Export').closest('tr')!;
    expect(within(exportRow).getByText(/Deprecated since/)).toBeInTheDocument();
    const viewRow = within(sales).getByText('Sales.Customers.View').closest('tr')!;
    expect(within(viewRow).getByText('View customers')).toBeInTheDocument();
    expect(within(viewRow).getByText('Active')).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Inventory' })).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Authorization' })).toBeInTheDocument();
  });

  it('uses the Arabic names in Arabic', async () => {
    await i18n.changeLanguage('ar');
    server.use(http.get(url, () => HttpResponse.json(catalog)));
    renderWithProviders(<PermissionsCatalogPage />, { permissions });

    const sales = await screen.findByRole('region', { name: 'المبيعات' });
    expect(within(sales).getByText('عرض العملاء')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'دليل الصلاحيات' })).toBeInTheDocument();
  });

  it('says when no service has sent its permissions', async () => {
    server.use(http.get(url, () => HttpResponse.json([])));
    renderWithProviders(<PermissionsCatalogPage />, { permissions });
    expect(await screen.findByText('No service has sent its permissions yet.')).toBeInTheDocument();
  });

  it('says so when the API refuses access', async () => {
    server.use(http.get(url, () => HttpResponse.json({ status: 403 }, { status: 403 })));
    renderWithProviders(<PermissionsCatalogPage />, { permissions });
    expect(await screen.findByText('Access denied')).toBeInTheDocument();
  });
});
