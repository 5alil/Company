import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import type { AuditRecordDto } from '@shared/api/generated/audit/model';
import { env } from '@shared/config/env';
import { renderWithProviders } from '@test/render';
import { server } from '@test/setup';
import { EntityHistoryPage } from '.';

const permissions = ['Audit.Records.View'];
const path = '/audit/history/:service/:entityType/:entityId';
const route = '/audit/history/Sales/Customer/c-1';

const step = (id: string, action: string, changes: AuditRecordDto['changes'], overrides: Partial<AuditRecordDto> = {}): AuditRecordDto => ({
  id,
  category: 'DataChange',
  service: 'Sales',
  action,
  entityType: 'Customer',
  entityId: 'c-1',
  entityLabel: 'Al Noor Trading',
  actor: { type: 'User', userId: 'u-admin', name: 'Administrator' },
  correlationId: `trace-${id}`,
  occurredAtUtc: '2026-12-08T12:45:00Z',
  changes,
  details: {},
  ...overrides,
});

describe('entity-history', () => {
  it('shows every step of one record, oldest first, with its changes', async () => {
    let asked = '';
    server.use(
      http.get(`${env.apiBaseUrl}/audit/entities/:service/:entityType/:entityId/history`, ({ params }) => {
        asked = `${String(params.service)}/${String(params.entityType)}/${String(params.entityId)}`;
        return HttpResponse.json([
          step('1', 'Created', [{ property: 'Name', oldValue: null, newValue: 'Al Noor' }], { entityLabel: 'Al Noor' }),
          step('2', 'Updated', [{ property: 'Name', oldValue: 'Al Noor', newValue: 'Al Noor Trading' }], {
            actor: { type: 'System', userId: null, name: 'sales-consumer' },
          }),
        ]);
      }),
    );
    renderWithProviders(<EntityHistoryPage />, { permissions, route, path });

    expect(await screen.findByRole('heading', { level: 1, name: 'History of Customer Al Noor Trading' })).toBeInTheDocument();
    expect(asked).toBe('Sales/Customer/c-1');
    const steps = screen.getAllByRole('listitem');
    expect(steps).toHaveLength(2);
    expect(within(steps[0]!).getByText('Created')).toBeInTheDocument();
    expect(within(steps[0]!).getByText('by Administrator')).toBeInTheDocument();
    expect(within(steps[1]!).getByText('Updated')).toBeInTheDocument();
    expect(within(steps[1]!).getByText('by System (sales-consumer)')).toBeInTheDocument();
    expect(within(steps[1]!).getByText('Al Noor Trading')).toBeInTheDocument();
    expect(within(steps[1]!).getByRole('link', { name: 'Everything in this request' })).toHaveAttribute('href', '/audit/log?correlationId=trace-2');
    expect(screen.getByRole('link', { name: 'Show in the audit log' })).toHaveAttribute(
      'href',
      '/audit/log?service=Sales&entityType=Customer&entityId=c-1',
    );
  });

  it('says so when nothing was recorded', async () => {
    server.use(http.get(`${env.apiBaseUrl}/audit/entities/:service/:entityType/:entityId/history`, () => HttpResponse.json([])));
    renderWithProviders(<EntityHistoryPage />, { permissions, route, path });

    expect(await screen.findByText('No changes were recorded for this record.')).toBeInTheDocument();
  });

  it('says so when the API refuses access', async () => {
    server.use(
      http.get(`${env.apiBaseUrl}/audit/entities/:service/:entityType/:entityId/history`, () => HttpResponse.json({ status: 403 }, { status: 403 })),
    );
    renderWithProviders(<EntityHistoryPage />, { permissions, route, path });

    expect(await screen.findByText('Access denied')).toBeInTheDocument();
  });
});
