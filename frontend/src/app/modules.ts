import { salesModule } from '@modules/sales';
import type { AppModule } from '@shared/types/module';
import { inventoryModule } from '@modules/inventory';
// plop:module-imports

/**
 * Every business module the app mounts, in sidebar order. The router and the sidebar read this list;
 * nothing else in app/ imports a module. `npm run generate:module` adds new modules here.
 */
export const appModules: readonly AppModule[] = [
  salesModule,
  inventoryModule,
  // plop:module-list
];
