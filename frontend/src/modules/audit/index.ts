import type { AppModule } from '@shared/types/module';
import { auditNav } from './nav';
import { auditPermissions } from './permissions';
import { auditRoutes } from './routes';

/** Public API of the module: the only thing app/ imports. The audit trail of every service (Audit service). */
export const auditModule = {
  name: 'audit',
  routes: auditRoutes,
  nav: auditNav,
  navSection: 'common:nav.administration',
  permissions: auditPermissions,
} satisfies AppModule;
