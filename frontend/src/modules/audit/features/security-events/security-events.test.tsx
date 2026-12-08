import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { AuditFacetsDto, AuditRecordDto, AuditUserDto } from '@shared/api/generated/audit/model';
import { env } from '@shared/config/env';
import { i18n } from '@shared/i18n/config';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { SecurityEventsPage } from '.';

const base = `${env.apiBaseUrl}/audit`;
const permissions = ['Audit.SecurityEvents.View'];

const facets: AuditFacetsDto = {
  categories: ['Security'],
  services: [{ service: 'Identity', entityTypes: ['User'] }],
  actions: [
    { category: 'Security', action: 'SignInFailed' },
    { category: 'Security', action: 'UserLockedOut' },
  ],
};

const sara: AuditUserDto = { id: 'u-sara', userName: 'sara', displayName: 'Sara', email: 'sara@company.local', isActive: true };

const event = (id: string, action: string, details: Record<string, string>, overrides: Partial<AuditRecordDto> = {}): AuditRecordDto => ({
  id,
  category: 'Security',
  service: 'Identity',
  action,
  entityType: 'User',
  entityId: 'u-sara',
  entityLabel: 'sara',
  actor: { type: 'User', userId: 'u-sara', name: 'Sara' },
  correlationId: null,
  occurredAtUtc: '2026-12-08T12:30:00Z',
  changes: [],
  details,
  ...overrides,
});

function mockSecurityApi(items: AuditRecordDto[]) {
  const requests: URLSearchParams[] = [];
  server.use(
    http.get(`${base}/facets`, () => HttpResponse.json(facets)),
    http.get(`${base}/users`, () => HttpResponse.json([sara])),
    http.get(`${base}/records`, ({ request }) => {
      requests.push(new URL(request.url).searchParams);
      return HttpResponse.json({ items, nextCursor: null });
    }),
  );
  return { last: () => requests.at(-1)! };
}

describe('security-events', () => {
  afterEach(() => i18n.changeLanguage('en'));

  it('lists failed sign-ins with their reason and lockouts with their end', async () => {
    const api = mockSecurityApi([
      event('e-2', 'UserLockedOut', { lockedUntilUtc: '2026-12-08T12:45:00Z' }),
      event('e-1', 'SignInFailed', { reason: 'InvalidCredentials', userName: 'sara' }),
      event('e-0', 'SignInFailed', { reason: 'InvalidCredentials', userName: 'ghost' }, { entityId: null, entityLabel: null, actor: { type: 'Anonymous', userId: null, name: 'ghost' } }),
    ]);
    renderWithProviders(<SecurityEventsPage />, { permissions, route: '/audit/security-events', path: '/audit/security-events' });

    expect(screen.getByRole('heading', { level: 1, name: 'Security events' })).toBeInTheDocument();
    const failed = (await screen.findAllByText('Sign-in failed', { selector: 'span' }))[0]!.closest('tr')!;
    expect(within(failed).getByText('sara')).toBeInTheDocument();
    expect(within(failed).getByText('Wrong user name or password')).toBeInTheDocument();
    const locked = screen.getByText('Locked out', { selector: 'span' }).closest('tr')!;
    expect(within(locked).getByText(/^Locked until /)).toBeInTheDocument();
    expect(screen.getByText('ghost (unknown user)')).toBeInTheDocument();
    expect(api.last().get('category')).toBe('Security');
  });

  it('filters by event and by the user the event is about', async () => {
    const api = mockSecurityApi([event('e-1', 'SignInFailed', { reason: 'LockedOut', userName: 'sara' })]);
    const user = userEvent.setup();
    renderWithProviders(<SecurityEventsPage />, { permissions, route: '/audit/security-events', path: '/audit/security-events' });
    await screen.findByText('Account locked');

    await user.selectOptions(await screen.findByRole('combobox', { name: 'Event' }), 'UserLockedOut');
    await waitFor(() => expect(api.last().get('action')).toBe('UserLockedOut'));

    await user.type(screen.getByRole('combobox', { name: 'User' }), 'sar');
    await user.click(await screen.findByRole('option', { name: /Sara/ }));
    await waitFor(() => expect(api.last().get('entityId')).toBe('u-sara'));
    expect(api.last().has('actorId')).toBe(false);
  });

  it('is in Arabic', async () => {
    await i18n.changeLanguage('ar');
    mockSecurityApi([event('e-1', 'SignInFailed', { reason: 'InvalidCredentials', userName: 'sara' })]);
    renderWithProviders(<SecurityEventsPage />, { permissions, route: '/audit/security-events', path: '/audit/security-events' });

    expect(screen.getByRole('heading', { level: 1, name: 'الأحداث الأمنية' })).toBeInTheDocument();
    expect(await screen.findByText('اسم المستخدم أو كلمة المرور غير صحيحة')).toBeInTheDocument();
  });
});
