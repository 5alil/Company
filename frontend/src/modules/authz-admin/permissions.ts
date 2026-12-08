/** Same strings as the backend (`Authorization.<Resource>.<Action>`). Show/hide only; the API enforces. */
export const authzAdminPermissions = {
  catalog: {
    view: 'Authorization.Catalog.View',
  },
  roles: {
    view: 'Authorization.Roles.View',
    manage: 'Authorization.Roles.Manage',
  },
  userRoles: {
    manage: 'Authorization.UserRoles.Manage',
  },
} as const;
