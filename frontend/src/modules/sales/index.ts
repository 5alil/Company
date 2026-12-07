import type { AppModule } from '@shared/types/module';
import { salesNav } from './nav';
import { salesPermissions } from './permissions';
import { salesRoutes } from './routes';

/** Public API of the module: the only thing app/ imports. */
export const salesModule = {
  name: 'sales',
  routes: salesRoutes,
  nav: salesNav,
  permissions: salesPermissions,
} satisfies AppModule;
