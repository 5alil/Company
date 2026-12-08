import { useQuery } from '@tanstack/react-query';
import { getOverview } from '@shared/api/generated/authz/authz';
import { authzAdminKeys } from '../../../shared/api/queryKeys';

/** Counts, users waiting for a role, and the services' manifests. */
export function useOverviewQuery() {
  return useQuery({
    queryKey: authzAdminKeys.overview(),
    queryFn: ({ signal }) => getOverview({ signal }),
  });
}
