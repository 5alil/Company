import type { CatalogServiceDto, PermissionDto, RoleDto, UserAccessDto, UserSummaryDto } from '@shared/api/generated/authz/model';

/** Test data for the authz-admin features: the catalog as the Sales, Inventory and Authorization manifests leave it. */

const permission = (code: string, en: string, ar: string, deprecated = false): PermissionDto => ({
  code,
  service: code.split('.')[0]!,
  displayNameEn: en,
  displayNameAr: ar,
  descriptionEn: `${en}.`,
  descriptionAr: `${ar}.`,
  isDeprecated: deprecated,
  deprecatedAtUtc: deprecated ? '2026-12-05T10:00:00Z' : null,
});

const service = (name: string, permissions: PermissionDto[]): CatalogServiceDto => ({
  service: name,
  manifestVersion: `${name.toLowerCase()}-0123456789abcdef`,
  manifestPublishedAtUtc: '2026-12-08T08:00:00Z',
  lastManifestReceivedAtUtc: '2026-12-08T08:00:01Z',
  permissions,
});

export const catalog: CatalogServiceDto[] = [
  service('Authorization', [
    permission('Authorization.Catalog.View', 'View the permission catalog', 'عرض دليل الصلاحيات'),
    permission('Authorization.Roles.Manage', 'Manage roles', 'إدارة الأدوار'),
    permission('Authorization.Roles.View', 'View roles', 'عرض الأدوار'),
    permission('Authorization.UserRoles.Manage', 'Manage user roles', 'إدارة أدوار المستخدمين'),
  ]),
  service('Inventory', [
    permission('Inventory.Warehouses.Manage', 'Manage warehouses', 'إدارة المستودعات'),
    permission('Inventory.Warehouses.View', 'View warehouses', 'عرض المستودعات'),
  ]),
  service('Sales', [
    permission('Sales.Customers.Export', 'Export customers', 'تصدير العملاء', true),
    permission('Sales.Customers.Manage', 'Manage customers', 'إدارة العملاء'),
    permission('Sales.Customers.View', 'View customers', 'عرض العملاء'),
  ]),
];

export const role = (overrides: Partial<RoleDto>): RoleDto => ({
  id: 'r-1',
  version: 1,
  name: 'Role',
  description: null,
  isSystem: false,
  permissions: [],
  userCount: 0,
  createdAtUtc: '2026-12-08T08:00:00Z',
  updatedAtUtc: null,
  ...overrides,
});

export const platformAdministrator = role({
  id: 'r-admin',
  name: 'Platform Administrator',
  description: 'Manages users and access.',
  isSystem: true,
  permissions: ['Authorization.Catalog.View', 'Authorization.Roles.Manage', 'Authorization.Roles.View', 'Authorization.UserRoles.Manage'],
  userCount: 1,
});

export const accessUser = (overrides: Partial<UserSummaryDto>): UserSummaryDto => ({
  id: 'u-1',
  userName: 'ahmed',
  email: 'ahmed@company.local',
  displayName: 'Ahmed',
  isActive: true,
  isExternal: false,
  roles: [],
  ...overrides,
});

export const userAccess = (overrides: Partial<UserAccessDto>): UserAccessDto => ({
  id: 'u-1',
  userName: 'ahmed',
  email: 'ahmed@company.local',
  displayName: 'Ahmed',
  isActive: true,
  isExternal: false,
  roles: [],
  effectivePermissions: [],
  permissionsVersion: 0,
  ...overrides,
});
