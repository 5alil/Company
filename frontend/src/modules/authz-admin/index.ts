import type { AppModule } from '@shared/types/module';
import { authzAdminNav } from './nav';
import { authzAdminPermissions } from './permissions';
import { authzAdminRoutes } from './routes';

/** Public API of the module: the only thing app/ imports. Permission catalog, roles and user roles (Authorization service). */
export const authzAdminModule = {
  name: 'authz-admin',
  routes: authzAdminRoutes,
  nav: authzAdminNav,
  navSection: 'common:nav.administration',
  permissions: authzAdminPermissions,
} satisfies AppModule;
