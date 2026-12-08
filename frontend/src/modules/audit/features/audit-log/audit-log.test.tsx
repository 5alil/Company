import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { AuditFacetsDto, AuditRecordDto, AuditUserDto } from '@shared/api/generated/audit/model';
import { env } from '@shared/config/env';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { AuditLogPage } from '.';

const base = `${env.apiBaseUrl}/audit`;
const permissions = ['Audit.Records.View'];

const facets: AuditFacetsDto = {
  categories: ['DataChange'],
  services: [
    { service: 'Inventory', entityTypes: ['Warehouse'] },
    { service: 'Sales', entityTypes: ['Customer'] },
  ],
  actions: [
    { category: 'DataChange', action: 'Created' },
    { category: 'DataChange', action: 'Updated' },
    { category: 'Security', action: 'SignInFailed' },
  ],
};

const admin: AuditUserDto = { id: 'u-admin', userName: 'admin', displayName: 'Administrator', email: 'admin@company.local', isActive: true };

const record = (id: string, overrides: Partial<AuditRecordDto> = {}): AuditRecordDto => ({
  id,
  category: 'DataChange',
  service: 'Sales',
  action: 'Updated',
  entityType: 'Customer',
  entityId: 'c-1',
  entityLabel: 'Al Noor Trading',
  actor: { type: 'User', userId: 'u-admin', name: 'Administrator' },
  correlationId: 'trace-1',
  occurredAtUtc: '2026-12-08T12:45:00Z',
  changes: [{ property: 'Phone', oldValue: '+966 11 000 0000', newValue: '+966 50 123 4567' }],
  details: {},
  ...overrides,
});

/** Records endpoint in pages of `pages`; every request's query string is kept. */
function mockAuditApi(pages: AuditRecordDto[][]) {
  const requests: URLSearchParams[] = [];
  server.use(
    http.get(`${base}/facets`, () => HttpResponse.json(facets)),
    http.get(`${base}/users`, () => HttpResponse.json([admin])),
    http.get(`${base}/records`, ({ request }) => {
      const params = new URL(request.url).searchParams;
      requests.push(params);
      const index = Number(params.get('cursor') ?? 0);
      return HttpResponse.json({ items: pages[index] ?? [], nextCursor: index + 1 < pages.length ? String(index + 1) : null });
    }),
  );
  return { requests, last: () => requests.at(-1)! };
}

describe('audit-log', () => {
  it('lists data changes with who, when, service, action, record and what changed', async () => {
    const api = mockAuditApi([[record('r-1')]]);
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log', path: '/audit/log' });

    expect(screen.getByRole('heading', { level: 1, name: 'Audit log' })).toBeInTheDocument();
    const row = (await screen.findByText('Al Noor Trading')).closest('tr')!;
    expect(within(row).getByText('Administrator')).toBeInTheDocument();
    expect(within(row).getByText('Sales')).toBeInTheDocument();
    expect(within(row).getByText('Updated')).toBeInTheDocument();
    expect(within(row).getByText('Customer')).toBeInTheDocument();
    expect(within(row).getByText('Phone')).toBeInTheDocument();
    expect(api.last().get('category')).toBe('DataChange');
    expect(api.last().get('pageSize')).toBe('25');
  });

  it('opens the details: Property / Old / New and links to the request and the record history', async () => {
    mockAuditApi([[record('r-1')]]);
    const user = userEvent.setup();
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log', path: '/audit/log' });

    await user.click(await screen.findByRole('button', { name: 'Details of Al Noor Trading' }));

    const dialog = screen.getByRole('dialog');
    const changes = within(dialog).getByRole('table', { name: 'Changes' });
    expect(within(changes).getByRole('columnheader', { name: 'Old value' })).toBeInTheDocument();
    const phone = within(changes).getByText('Phone').closest('tr')!;
    expect(within(phone).getByText('+966 11 000 0000')).toBeInTheDocument();
    expect(within(phone).getByText('+966 50 123 4567')).toBeInTheDocument();
    expect(within(dialog).getByText('trace-1')).toBeInTheDocument();
    expect(within(dialog).getByRole('link', { name: 'Everything in this request' })).toHaveAttribute('href', '/audit/log?correlationId=trace-1');
    expect(within(dialog).getByRole('link', { name: 'History of this record' })).toHaveAttribute('href', '/audit/history/Sales/Customer/c-1');
  });

  it('shows everything done in one request from ?correlationId=', async () => {
    const api = mockAuditApi([[record('r-1'), record('r-2', { service: 'Inventory', entityType: 'Warehouse', entityLabel: 'Riyadh Main' })]]);
    const user = userEvent.setup();
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log?correlationId=trace-1', path: '/audit/log' });

    expect(await screen.findByText('Riyadh Main')).toBeInTheDocument();
    expect(screen.getByText('Everything done in one request')).toBeInTheDocument();
    expect(api.last().get('correlationId')).toBe('trace-1');

    await user.click(screen.getByRole('button', { name: 'Show all' }));
    await waitFor(() => expect(api.last().has('correlationId')).toBe(false));
  });

  it('filters by service, action and user, and resets the record type with the service', async () => {
    const api = mockAuditApi([[record('r-1')]]);
    const user = userEvent.setup();
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log', path: '/audit/log' });
    await screen.findByText('Al Noor Trading');

    await user.selectOptions(await screen.findByRole('combobox', { name: 'Record type' }), 'Warehouse');
    await waitFor(() => expect(api.last().get('entityType')).toBe('Warehouse'));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Service' }), 'Sales');
    await waitFor(() => expect(api.last().get('service')).toBe('Sales'));
    expect(api.last().has('entityType')).toBe(false);
    // Only data-change actions are offered.
    const action = screen.getByRole('combobox', { name: 'Action' });
    expect(within(action).queryByRole('option', { name: 'Sign-in failed' })).not.toBeInTheDocument();
    await user.selectOptions(action, 'Updated');
    await waitFor(() => expect(api.last().get('action')).toBe('Updated'));

    await user.type(screen.getByRole('combobox', { name: 'User' }), 'adm');
    await user.click(await screen.findByRole('option', { name: /Administrator/ }));
    await waitFor(() => expect(api.last().get('actorId')).toBe('u-admin'));
    expect(screen.getByRole('button', { name: 'Remove the user filter Administrator' })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Clear filters' }));
    await waitFor(() => expect(api.last().has('service')).toBe(false));
    expect(api.last().has('actorId')).toBe(false);
  });

  it('sends the chosen days as a time range', async () => {
    const api = mockAuditApi([[record('r-1')]]);
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log?from=2026-12-01&to=2026-12-08', path: '/audit/log' });

    await screen.findByText('Al Noor Trading');
    expect(new Date(api.last().get('from')!).getTime()).toBe(new Date('2026-12-01T00:00:00').getTime());
    expect(new Date(api.last().get('to')!).getTime()).toBe(new Date('2026-12-08T23:59:59.999').getTime());
    expect(screen.queryByText('With no dates, the last 7 days are shown.')).not.toBeInTheDocument();
  });

  it('loads more with the next cursor', async () => {
    const api = mockAuditApi([[record('r-1')], [record('r-2', { entityLabel: 'Older customer' })]]);
    const user = userEvent.setup();
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log', path: '/audit/log' });

    await screen.findByText('Al Noor Trading');
    await user.click(screen.getByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('Older customer')).toBeInTheDocument();
    expect(screen.getByText('Al Noor Trading')).toBeInTheDocument();
    expect(api.last().get('cursor')).toBe('1');
    expect(screen.queryByRole('button', { name: 'Load more' })).not.toBeInTheDocument();
  });

  it('says so when the API refuses access', async () => {
    mockAuditApi([]);
    server.use(http.get(`${base}/records`, () => HttpResponse.json({ status: 403 }, { status: 403 })));
    renderWithProviders(<AuditLogPage />, { permissions, route: '/audit/log', path: '/audit/log' });

    expect(await screen.findByText('Access denied')).toBeInTheDocument();
  });
});
