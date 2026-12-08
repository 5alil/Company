import type { NavItem } from '@shared/types/module';
import { auditPermissions as p } from './permissions';

/** Sidebar entries, under "Administration" (see index.ts). labelKey lives in shared/i18n/locales/<lang>/audit.json. */
export const auditNav: NavItem[] = [
  { labelKey: 'audit:nav.log', path: '/audit/log', icon: 'audit', permission: p.records.view },
  { labelKey: 'audit:nav.securityEvents', path: '/audit/security-events', icon: 'security', permission: p.securityEvents.view },
];
