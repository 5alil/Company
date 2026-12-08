import type { NavItem } from '@shared/types/module';
import { authzAdminPermissions as p } from './permissions';

/** Sidebar entries, under "Administration" (see index.ts). labelKey lives in shared/i18n/locales/<lang>/authz-admin.json. */
export const authzAdminNav: NavItem[] = [
  { labelKey: 'authz-admin:nav.overview', path: '/authz-admin/overview', icon: 'dashboard', permission: p.catalog.view },
  { labelKey: 'authz-admin:nav.roles', path: '/authz-admin/roles', icon: 'roles', permission: p.roles.view },
  { labelKey: 'authz-admin:nav.userRoles', path: '/authz-admin/user-roles', icon: 'user-roles', permission: p.userRoles.manage },
  {
    labelKey: 'authz-admin:nav.userPermissions',
    path: '/authz-admin/user-permissions',
    icon: 'user-permissions',
    permission: [p.roles.view, p.userRoles.manage],
  },
  { labelKey: 'authz-admin:nav.catalog', path: '/authz-admin/permissions-catalog', icon: 'catalog', permission: p.catalog.view },
];
