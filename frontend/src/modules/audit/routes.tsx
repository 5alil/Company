import type { ModuleRoute } from '@shared/types/module';
import { auditPermissions as p } from './permissions';
import { AuditHomeRedirect } from './shared/components/AuditHomeRedirect';

/**
 * Mounted under /audit by app/router. Each page is lazy-loaded into its own chunk. Same rules as the API.
 * Other modules link to a record's history as `/audit/history/<Service>/<EntityType>/<id>` (no import).
 */
export const auditRoutes: ModuleRoute[] = [
  {
    index: true,
    element: (
      <AuditHomeRedirect
        screens={[
          { path: 'log', permission: p.records.view },
          { path: 'security-events', permission: p.securityEvents.view },
        ]}
      />
    ),
  },
  {
    path: 'log',
    handle: { permission: p.records.view },
    lazy: () => import('./features/audit-log').then((m) => ({ Component: m.AuditLogPage })),
  },
  {
    path: 'security-events',
    handle: { permission: p.securityEvents.view },
    lazy: () => import('./features/security-events').then((m) => ({ Component: m.SecurityEventsPage })),
  },
  {
    path: 'history/:service/:entityType/:entityId',
    handle: { permission: p.records.view },
    lazy: () => import('./features/entity-history').then((m) => ({ Component: m.EntityHistoryPage })),
  },
  // plop:routes
];
