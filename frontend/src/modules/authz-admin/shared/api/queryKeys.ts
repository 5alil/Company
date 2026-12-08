/** Query key factory for the authz-admin module; mutations invalidate through these keys. */
export const authzAdminKeys = {
  all: ['authz-admin'] as const,
  overview: () => [...authzAdminKeys.all, 'overview'] as const,
  catalog: () => [...authzAdminKeys.all, 'catalog'] as const,
  roles: {
    all: () => [...authzAdminKeys.all, 'roles'] as const,
    list: () => [...authzAdminKeys.roles.all(), 'list'] as const,
    users: (roleId: string) => [...authzAdminKeys.roles.all(), 'users', roleId] as const,
  },
  users: {
    all: () => [...authzAdminKeys.all, 'users'] as const,
    lists: () => [...authzAdminKeys.users.all(), 'list'] as const,
    list: (filters: object) => [...authzAdminKeys.users.lists(), filters] as const,
    detail: (id: string) => [...authzAdminKeys.users.all(), 'detail', id] as const,
  },
};
