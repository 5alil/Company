import type { RouteObject } from 'react-router';
import type { AnyOfPermissions } from '@shared/auth/permissions';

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
  /** Hidden from the sidebar when the user has none of these. */
  permission?: AnyOfPermissions;
}

/** Route metadata read by app/router to wrap routes in <RequirePermission>. */
export interface ModuleRouteHandle {
  /** Forbidden page when the user has none of these. */
  permission?: AnyOfPermissions;
}

export type ModuleRoute = RouteObject & { handle?: ModuleRouteHandle; children?: ModuleRoute[] };

export interface AppModule {
  /** URL prefix and i18n namespace, kebab-case: `sales`, `authz-admin`. */
  name: string;
  routes: ModuleRoute[];
  nav: NavItem[];
  /**
   * i18n key of the sidebar heading. Default: `<name>:nav.section`. Modules with the same key share one section, in
   * module order (e.g. `identity-admin` and `authz-admin` under "Administration").
   */
  navSection?: string;
  permissions: Record<string, unknown>;
}
