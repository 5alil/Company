/** Query key factory for the identity-admin module; mutations invalidate through these keys. */
export const identityAdminKeys = {
  all: ['identity-admin'] as const,
  users: {
    all: () => [...identityAdminKeys.all, 'users'] as const,
    lists: () => [...identityAdminKeys.users.all(), 'list'] as const,
    list: (filters: object) => [...identityAdminKeys.users.lists(), filters] as const,
    detail: (id: string) => [...identityAdminKeys.users.all(), 'detail', id] as const,
  },
  sessions: {
    all: () => [...identityAdminKeys.all, 'sessions'] as const,
    ofUser: (userId: string) => [...identityAdminKeys.sessions.all(), userId] as const,
  },
};
