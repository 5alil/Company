import type { AppModule } from '@shared/types/module';
import { identityAdminNav } from './nav';
import { identityAdminPermissions } from './permissions';
import { identityAdminRoutes } from './routes';

/** Public API of the module: the only thing app/ imports. Users and their sessions (Identity service). */
export const identityAdminModule = {
  name: 'identity-admin',
  routes: identityAdminRoutes,
  nav: identityAdminNav,
  navSection: 'common:nav.administration',
  permissions: identityAdminPermissions,
} satisfies AppModule;
