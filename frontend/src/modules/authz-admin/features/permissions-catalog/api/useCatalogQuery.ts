import { useQuery } from '@tanstack/react-query';
import { getPermissionCatalog } from '@shared/api/generated/authz/authz';
import { authzAdminKeys } from '../../../shared/api/queryKeys';

/**
 * Every service and its permissions, deprecated ones included (the roles editor shows those a role still holds).
 * Also used by the roles and user-permissions features through this feature's index.ts.
 */
export function useCatalogQuery({ enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: authzAdminKeys.catalog(),
    queryFn: ({ signal }) => getPermissionCatalog({ includeDeprecated: true }, { signal }),
    staleTime: 60_000,
    enabled,
  });
}
