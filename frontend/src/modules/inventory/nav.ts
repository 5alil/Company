import type { NavItem } from '@shared/types/module';
import { inventoryPermissions } from './permissions';

/** Sidebar entries. labelKey lives in shared/i18n/locales/<lang>/inventory.json. */
export const inventoryNav: NavItem[] = [
  { labelKey: 'inventory:nav.warehouses', path: '/inventory/warehouses', icon: 'warehouse', permission: [inventoryPermissions.warehouses.view, inventoryPermissions.warehouses.manage] },
];
