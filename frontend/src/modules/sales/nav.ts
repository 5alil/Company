import type { NavItem } from '@shared/types/module';
import { salesPermissions } from './permissions';

export const salesNav: NavItem[] = [
  { labelKey: 'sales:nav.customers', path: '/sales/customers', icon: 'users', permission: [salesPermissions.customers.view, salesPermissions.customers.manage] },
];
