import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { listUsers } from '@shared/api/generated/identity/identity';
import type { ListUsersParams } from '@shared/api/generated/identity/model';
import { identityAdminKeys } from '../../../shared/api/queryKeys';

/** One page of users (Identity). Keeps the previous page on screen while the next one loads. */
export function useUsersQuery(params: ListUsersParams) {
  return useQuery({
    queryKey: identityAdminKeys.users.list(params),
    queryFn: ({ signal }) => listUsers(params, { signal }),
    placeholderData: keepPreviousData,
  });
}
