import { Navigate } from 'react-router';
import type { ModuleRoute } from '@shared/types/module';
import { inventoryPermissions } from './permissions';

/** Mounted under /inventory by app/router. Each page is lazy-loaded into its own chunk. */
export const inventoryRoutes: ModuleRoute[] = [
  { index: true, element: <Navigate to="warehouses" replace /> },
  {
    path: 'warehouses',
    handle: { permission: [inventoryPermissions.warehouses.view, inventoryPermissions.warehouses.manage] },
    lazy: () => import('./features/warehouses').then((m) => ({ Component: m.WarehousesPage })),
  },
  // plop:routes
];
