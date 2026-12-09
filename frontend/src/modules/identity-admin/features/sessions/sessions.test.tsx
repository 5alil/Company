import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { SessionDto, UserDto } from '@shared/api/generated/identity/model';
import { env } from '@shared/config/env';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { SessionsPage } from '.';

const url = `${env.apiBaseUrl}/identity/users`;
const permissions = ['Identity.Sessions.Manage'];

const ahmed: UserDto = {
  id: 'u-1',
  userName: 'ahmed',
  email: 'ahmed@company.local',
  displayName: 'Ahmed',
  status: 'Active',
  source: 'Local',
  lockedUntilUtc: null,
  mustChangePassword: false,
  createdAtUtc: '2026-12-01T10:00:00Z',
  updatedAtUtc: null,
  lastSignInAtUtc: null,
  version: 1,
};

function mockSessionsApi(initial: SessionDto[]) {
  let sessions = [...initial];
  server.use(
    http.get(url, () => HttpResponse.json({ items: [ahmed], totalCount: 1, page: 1, pageSize: 10 })),
    http.get(`${url}/:id`, () => HttpResponse.json(ahmed)),
    http.get(`${url}/:id/sessions`, () => HttpResponse.json(sessions)),
    http.delete(`${url}/:id/sessions/:sessionId`, ({ params }) => {
      sessions = sessions.map((s) => (s.id === params.sessionId ? { ...s, status: 'revoked' } : s));
      return new HttpResponse(null, { status: 204 });
    }),
    http.delete(`${url}/:id/sessions`, () => {
      const revoked = sessions.filter((s) => s.status === 'valid').length;
      sessions = sessions.map((s) => ({ ...s, status: 'revoked' }));
      return HttpResponse.json({ revoked });
    }),
  );
}

const session = (id: string, status = 'valid'): SessionDto => ({ id, clientId: 'web-bff', createdAtUtc: '2026-12-08T09:00:00Z', status });

describe('sessions', () => {
  it('picks a user, then lists their sessions', async () => {
    mockSessionsApi([session('s-1'), session('s-0', 'revoked')]);
    const user = userEvent.setup();
    renderWithProviders(<SessionsPage />, { permissions, route: '/sessions', path: '/sessions' });

    expect(screen.getByRole('heading', { level: 1, name: 'Sessions' })).toBeInTheDocument();
    await user.click(await screen.findByRole('button', { name: 'Show sessions of Ahmed' }));

    expect(await screen.findByRole('heading', { name: /Sessions of Ahmed/ })).toBeInTheDocument();
    const active = (await screen.findByText('s-1')).closest('tr')!;
    expect(within(active).getByText('Active')).toBeInTheDocument();
    expect(within(screen.getByText('s-0').closest('tr')!).getByText('Ended')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'End session s-0' })).not.toBeInTheDocument();
  });

  it('ends one session', async () => {
    mockSessionsApi([session('s-1'), session('s-2')]);
    const user = userEvent.setup();
    renderWithProviders(<SessionsPage />, { permissions, route: '/sessions?userId=u-1', path: '/sessions' });

    await user.click(await screen.findByRole('button', { name: 'End session s-1' }));
    await waitFor(() => expect(within(screen.getByText('s-1').closest('tr')!).getByText('Ended')).toBeInTheDocument());
    expect(screen.getByRole('button', { name: 'End session s-2' })).toBeInTheDocument();
  });

  it('ends every session after confirmation', async () => {
    mockSessionsApi([session('s-1'), session('s-2')]);
    const user = userEvent.setup();
    renderWithProviders(<SessionsPage />, { permissions, route: '/sessions?userId=u-1', path: '/sessions' });

    await screen.findByText('s-1');
    await user.click(screen.getByRole('button', { name: 'End all sessions' }));
    expect(screen.getByText('End every open session of Ahmed? They must sign in again.')).toBeInTheDocument();
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'End all sessions' }));

    expect(await screen.findByText('2 sessions ended.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'End all sessions' })).not.toBeInTheDocument();
  });

  it('says so when the API refuses access', async () => {
    server.use(http.get(`${url}/:id/sessions`, () => HttpResponse.json({ status: 403 }, { status: 403 })), http.get(`${url}/:id`, () => HttpResponse.json(ahmed)));
    renderWithProviders(<SessionsPage />, { permissions, route: '/sessions?userId=u-1', path: '/sessions' });

    expect(await screen.findByText('Access denied')).toBeInTheDocument();
  });
});
