import type { RouteObject } from 'react-router';
import type { Permission } from '@shared/auth/permissions';

/**
 * Contract between app/ and a business module. Each modules/<m>/index.ts exports one of these;
 * app/ never imports anything else from a module.
 */

export interface NavItem {
  /** i18n key, namespaced by module: `sales:nav.orders`. */
  labelKey: string;
  /** Absolute path, e.g. `/sales/orders`. */
  path: string;
  icon?: string;
  /** Hidden from the sidebar when the user lacks it. */
  permission?: Permission;
}

/** Route metadata read by app/router to wrap routes in <RequirePermission>. */
export interface ModuleRouteHandle {
  permission?: Permission;
}

export type ModuleRoute = RouteObject & { handle?: ModuleRouteHandle; children?: ModuleRoute[] };

export interface AppModule {
  /** URL prefix and i18n namespace, kebab-case: `sales`, `authz-admin`. */
  name: string;
  routes: ModuleRoute[];
  nav: NavItem[];
  permissions: Record<string, unknown>;
}
