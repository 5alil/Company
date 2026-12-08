/** Query key factory for the audit module. The audit trail is read only, so nothing invalidates these keys. */
export const auditKeys = {
  all: ['audit'] as const,
  records: {
    all: () => [...auditKeys.all, 'records'] as const,
    list: (filters: object) => [...auditKeys.records.all(), 'list', filters] as const,
  },
  history: (service: string, entityType: string, entityId: string) => [...auditKeys.all, 'history', service, entityType, entityId] as const,
  facets: () => [...auditKeys.all, 'facets'] as const,
  users: (search: string) => [...auditKeys.all, 'users', search] as const,
};
