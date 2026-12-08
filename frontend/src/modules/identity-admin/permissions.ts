/** Same strings as the backend (`Identity.<Resource>.<Action>`). Show/hide only; the API enforces. */
export const identityAdminPermissions = {
  users: {
    view: 'Identity.Users.View',
    manage: 'Identity.Users.Manage',
  },
  sessions: {
    manage: 'Identity.Sessions.Manage',
  },
} as const;
