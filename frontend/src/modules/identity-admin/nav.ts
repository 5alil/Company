import type { NavItem } from '@shared/types/module';
import { identityAdminPermissions as p } from './permissions';

/** Sidebar entries, under "Administration" (see index.ts). labelKey lives in shared/i18n/locales/<lang>/identity-admin.json. */
export const identityAdminNav: NavItem[] = [
  { labelKey: 'identity-admin:nav.users', path: '/identity-admin/users', icon: 'users', permission: [p.users.view, p.users.manage] },
  { labelKey: 'identity-admin:nav.sessions', path: '/identity-admin/sessions', icon: 'sessions', permission: p.sessions.manage },
];
