import { createBrowserRouter, type RouteObject } from 'react-router';
import type { ModuleRoute } from '@shared/types/module';
import { AuthCallbackPage } from '../auth/AuthCallbackPage';
import { LoggedOutPage } from '../auth/LoggedOutPage';
import { LoginPage } from '../auth/LoginPage';
import { AppErrorBoundary } from '../errors/AppErrorBoundary';
import { NotFoundPage } from '../errors/NotFoundPage';
import { AppShell } from '../layout/AppShell';
import { HomePage } from '../layout/HomePage';
import { appModules } from '../modules';
import { RequireAuth } from './guards/RequireAuth';
import { RequirePermission } from './guards/RequirePermission';

/**
 * Wraps every module route that declares `handle.permission` in <RequirePermission>.
 * Modules cannot import app/, so they declare the permission and the router enforces it.
 */
function withPermissionGuards(routes: readonly ModuleRoute[]): RouteObject[] {
  return routes.map((route) => {
    const guarded = (route.children ? { ...route, children: withPermissionGuards(route.children) } : route) as RouteObject;
    const permission = route.handle?.permission;
    return permission ? { element: <RequirePermission permission={permission} />, children: [guarded] } : guarded;
  });
}

export const routes: RouteObject[] = [
  {
    errorElement: <AppErrorBoundary />,
    children: [
      { path: 'login', element: <LoginPage /> },
      { path: 'auth/callback', element: <AuthCallbackPage /> },
      { path: 'auth/logged-out', element: <LoggedOutPage /> },
      {
        element: (
          <RequireAuth>
            <AppShell />
          </RequireAuth>
        ),
        children: [
          {
            errorElement: <AppErrorBoundary />,
            children: [
              { index: true, element: <HomePage /> },
              ...appModules.map((module) => ({ path: module.name, children: withPermissionGuards(module.routes) })),
              { path: '*', element: <NotFoundPage /> },
            ],
          },
        ],
      },
    ],
  },
];

export const createAppRouter = () => createBrowserRouter(routes);
