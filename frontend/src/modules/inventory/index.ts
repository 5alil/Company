import type { AppModule } from '@shared/types/module';
import { inventoryNav } from './nav';
import { inventoryPermissions } from './permissions';
import { inventoryRoutes } from './routes';

/** Public API of the module: the only thing app/ imports. */
export const inventoryModule = {
  name: 'inventory',
  routes: inventoryRoutes,
  nav: inventoryNav,
  permissions: inventoryPermissions,
} satisfies AppModule;
