import { Navigate } from 'react-router';
import type { ModuleRoute } from '@shared/types/module';
import { identityAdminPermissions as p } from './permissions';

/** Mounted under /identity-admin by app/router. Each page is lazy-loaded into its own chunk. Same rules as the API. */
export const identityAdminRoutes: ModuleRoute[] = [
  { index: true, element: <Navigate to="users" replace /> },
  {
    path: 'users',
    handle: { permission: [p.users.view, p.users.manage] },
    lazy: () => import('./features/users').then((m) => ({ Component: m.UsersPage })),
  },
  {
    path: 'sessions',
    handle: { permission: p.sessions.manage },
    lazy: () => import('./features/sessions').then((m) => ({ Component: m.SessionsPage })),
  },
  // plop:routes
];
