/** Same strings as the backend (`Audit.<Resource>.<Action>`). Show/hide only; the API enforces. */
export const auditPermissions = {
  records: {
    /** Data changes (create, update, delete) of every service. */
    view: 'Audit.Records.View',
  },
  securityEvents: {
    /** Sign-ins, failed sign-ins, lockouts, password changes, ended sessions. */
    view: 'Audit.SecurityEvents.View',
  },
} as const;
