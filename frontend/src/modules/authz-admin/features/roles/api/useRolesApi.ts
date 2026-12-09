import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { createRole, deleteRole, listRoles, listRoleUsers, updateRole } from '@shared/api/generated/authz/authz';
import type { RoleRequest } from '@shared/api/generated/authz/model';
import { isConcurrencyConflict } from '@shared/api/problemDetails';
import { authzAdminKeys } from '../../../shared/api/queryKeys';

/** Every role, system roles first. Also used by the user-roles feature (through this feature's index.ts). */
export function useRolesQuery() {
  return useQuery({
    queryKey: authzAdminKeys.roles.list(),
    queryFn: ({ signal }) => listRoles({ signal }),
  });
}

export function useRoleUsersQuery(roleId: string | null) {
  return useQuery({
    queryKey: authzAdminKeys.roles.users(roleId ?? ''),
    queryFn: ({ signal }) => listRoleUsers(roleId!, { signal }),
    enabled: roleId !== null,
  });
}

/** A role change changes its users' permissions: refresh roles, users and the overview. */
function useInvalidateAccess() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: authzAdminKeys.roles.all() }),
      queryClient.invalidateQueries({ queryKey: authzAdminKeys.users.all() }),
      queryClient.invalidateQueries({ queryKey: authzAdminKeys.overview() }),
    ]);
}

export function useCreateRoleMutation() {
  const invalidate = useInvalidateAccess();
  return useMutation({ mutationFn: (request: RoleRequest) => createRole(request), onSuccess: invalidate });
}

export function useUpdateRoleMutation() {
  const invalidate = useInvalidateAccess();
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: RoleRequest }) => updateRole(id, request),
    onSuccess: invalidate,
    // Someone else saved first: fetch their version, so reopening the form starts from it.
    onError: (error) => (isConcurrencyConflict(error) ? invalidate() : undefined),
  });
}

export function useDeleteRoleMutation() {
  const invalidate = useInvalidateAccess();
  return useMutation({ mutationFn: (id: string) => deleteRole(id), onSuccess: invalidate });
}
