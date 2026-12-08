import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import type { OverviewDto } from '@shared/api/generated/authz/model';
import { env } from '@shared/config/env';
import { i18n } from '@shared/i18n/config';
import { accessUser } from '@test/fixtures/authz';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { OverviewPage } from '.';

const url = `${env.apiBaseUrl}/authz/overview`;
const admin = ['Authorization.Catalog.View', 'Authorization.Roles.View', 'Authorization.UserRoles.Manage', 'Identity.Users.View'];

const overview = (overrides: Partial<OverviewDto> = {}): OverviewDto => ({
  userCount: 7,
  roleCount: 3,
  serviceCount: 3,
  usersWithoutRoleCount: 2,
  usersWithoutRole: [accessUser({ id: 'u-1', userName: 'ahmed', displayName: 'Ahmed' }), accessUser({ id: 'u-2', userName: 'sara', displayName: 'Sara', isExternal: true })],
  services: [
    { service: 'Authorization', permissionCount: 4, deprecatedCount: 0, lastManifestReceivedAtUtc: '2026-12-08T08:00:00Z' },
    { service: 'Inventory', permissionCount: 2, deprecatedCount: 0, lastManifestReceivedAtUtc: '2026-12-08T08:00:00Z' },
    { service: 'Sales', permissionCount: 2, deprecatedCount: 1, lastManifestReceivedAtUtc: '2026-12-08T08:00:00Z' },
  ],
  missingServices: ['Identity'],
  ...overrides,
});

describe('overview', () => {
  afterEach(() => i18n.changeLanguage('en'));

  it('shows the counts, the users waiting for a role and the missing manifests', async () => {
    server.use(http.get(url, () => HttpResponse.json(overview())));
    renderWithProviders(<OverviewPage />, { permissions: admin });

    expect(screen.getByRole('heading', { level: 1, name: 'Administration' })).toBeInTheDocument();
    expect(await screen.findByRole('link', { name: /7\s*Users/ })).toHaveAttribute('href', '/identity-admin/users');
    expect(screen.getByRole('link', { name: /3\s*Roles/ })).toHaveAttribute('href', '/authz-admin/roles');
    expect(screen.getByRole('link', { name: /2\s*Users with no role/ })).toHaveAttribute('href', '/authz-admin/user-roles?withoutRoles=true');
    expect(screen.getByText('Permissions not received from: Identity')).toBeInTheDocument();

    const waiting = screen.getByRole('region', { name: 'Waiting for access' });
    expect(within(waiting).getByText('Ahmed')).toBeInTheDocument();
    expect(within(waiting).getByText('SSO')).toBeInTheDocument();
    expect(within(waiting).getByRole('link', { name: 'Assign roles' })).toBeInTheDocument();

    const services = screen.getByRole('region', { name: 'Services' });
    const sales = within(services).getByText('Sales').closest('tr')!;
    expect(within(sales).getByText('1')).toBeInTheDocument();
  });

  it('says when every service has reported and every user has a role', async () => {
    server.use(http.get(url, () => HttpResponse.json(overview({ missingServices: [], usersWithoutRoleCount: 0, usersWithoutRole: [] }))));
    renderWithProviders(<OverviewPage />, { permissions: ['Authorization.Catalog.View'] });

    expect(await screen.findByText('Every expected service has sent its permissions.')).toBeInTheDocument();
    expect(screen.getByText('Every user has at least one role.')).toBeInTheDocument();
    // Without the other admin permissions the numbers are not links.
    expect(screen.queryByRole('link', { name: /Users/ })).not.toBeInTheDocument();
  });

  it('says so when the API refuses access', async () => {
    server.use(http.get(url, () => HttpResponse.json({ status: 403 }, { status: 403 })));
    renderWithProviders(<OverviewPage />, { permissions: admin });
    expect(await screen.findByText('Access denied')).toBeInTheDocument();
  });

  it('renders in Arabic', async () => {
    await i18n.changeLanguage('ar');
    server.use(http.get(url, () => HttpResponse.json(overview({ missingServices: ['Identity', 'Payments'] }))));
    renderWithProviders(<OverviewPage />, { permissions: admin });

    expect(await screen.findByText('لم تصل الصلاحيات من: الهوية، المدفوعات')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 2, name: 'بانتظار الصلاحيات' })).toBeInTheDocument();
  });
});
