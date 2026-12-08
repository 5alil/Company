import { Navigate } from 'react-router';
import type { ModuleRoute } from '@shared/types/module';
import { salesPermissions } from './permissions';

/** Mounted under /sales by app/router. Each page is lazy-loaded into its own chunk. */
export const salesRoutes: ModuleRoute[] = [
  { index: true, element: <Navigate to="customers" replace /> },
  {
    path: 'customers',
    handle: { permission: [salesPermissions.customers.view, salesPermissions.customers.manage] },
    lazy: () => import('./features/customers').then((m) => ({ Component: m.CustomersPage })),
  },
  // plop:routes
];
