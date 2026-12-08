import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { assignRole, getUserAccess, listUserAccess, removeRole } from '@shared/api/generated/authz/authz';
import type { ListUserAccessParams } from '@shared/api/generated/authz/model';
import { authzAdminKeys } from '../../../shared/api/queryKeys';

/** One page of users with their roles. Also used by the user-permissions feature (through this feature's index.ts). */
export function useAccessUsersQuery(params: ListUserAccessParams, { enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: authzAdminKeys.users.list(params),
    queryFn: ({ signal }) => listUserAccess(params, { signal }),
    placeholderData: keepPreviousData,
    enabled,
  });
}

/** A user's roles and effective permissions. Also used by the user-permissions feature. */
export function useUserAccessQuery(userId: string | null) {
  return useQuery({
    queryKey: authzAdminKeys.users.detail(userId ?? ''),
    queryFn: ({ signal }) => getUserAccess(userId!, { signal }),
    enabled: userId !== null,
  });
}

/** Assigning or removing changes the user, the roles' user counts and the overview. */
function useInvalidateAccess() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: authzAdminKeys.users.all() }),
      queryClient.invalidateQueries({ queryKey: authzAdminKeys.roles.all() }),
      queryClient.invalidateQueries({ queryKey: authzAdminKeys.overview() }),
    ]);
}

export function useAssignRoleMutation() {
  const invalidate = useInvalidateAccess();
  return useMutation({
    mutationFn: ({ userId, roleId }: { userId: string; roleId: string }) => assignRole(userId, { roleId }),
    onSuccess: invalidate,
  });
}

export function useRemoveRoleMutation() {
  const invalidate = useInvalidateAccess();
  return useMutation({
    mutationFn: ({ userId, roleId }: { userId: string; roleId: string }) => removeRole(userId, roleId),
    onSuccess: invalidate,
  });
}
