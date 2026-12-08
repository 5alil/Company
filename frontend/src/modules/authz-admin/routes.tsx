import { Navigate } from 'react-router';
import type { ModuleRoute } from '@shared/types/module';
import { authzAdminPermissions as p } from './permissions';

/** Mounted under /authz-admin by app/router. Each page is lazy-loaded into its own chunk. Same rules as the API. */
export const authzAdminRoutes: ModuleRoute[] = [
  { index: true, element: <Navigate to="overview" replace /> },
  {
    path: 'overview',
    handle: { permission: p.catalog.view },
    lazy: () => import('./features/overview').then((m) => ({ Component: m.OverviewPage })),
  },
  {
    path: 'permissions-catalog',
    handle: { permission: p.catalog.view },
    lazy: () => import('./features/permissions-catalog').then((m) => ({ Component: m.PermissionsCatalogPage })),
  },
  {
    path: 'roles',
    handle: { permission: p.roles.view },
    lazy: () => import('./features/roles').then((m) => ({ Component: m.RolesPage })),
  },
  {
    path: 'user-roles',
    handle: { permission: p.userRoles.manage },
    lazy: () => import('./features/user-roles').then((m) => ({ Component: m.UserRolesPage })),
  },
  {
    path: 'user-permissions',
    handle: { permission: [p.roles.view, p.userRoles.manage] },
    lazy: () => import('./features/user-permissions').then((m) => ({ Component: m.UserPermissionsPage })),
  },
  // plop:routes
];
