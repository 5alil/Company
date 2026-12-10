import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  createUser,
  disableUser,
  enableUser,
  resetPassword,
  unlockUser,
  updateUser,
} from '@shared/api/generated/identity/identity';
import type { CreateUserRequest, UpdateUserRequest } from '@shared/api/generated/identity/model';
import { useIdempotencyKeys } from '@shared/api/idempotency';
import { isConcurrencyConflict } from '@shared/api/problemDetails';
import { identityAdminKeys } from '../../../shared/api/queryKeys';

/** Every change refreshes the users lists (and the user's sessions: disabling or resetting ends them). */
function useInvalidateUsers() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: identityAdminKeys.users.all() }),
      queryClient.invalidateQueries({ queryKey: identityAdminKeys.sessions.all() }),
    ]);
}

export function useCreateUserMutation() {
  const invalidate = useInvalidateUsers();
  // Pressing Save again after a lost answer sends the same key: one user (round-3 B-03).
  const keys = useIdempotencyKeys();
  return useMutation({
    mutationFn: (request: CreateUserRequest) => createUser(request, { headers: keys.headersFor(request) }),
    onSuccess: () => {
      keys.reset();
      return invalidate();
    },
  });
}

export function useUpdateUserMutation() {
  const invalidate = useInvalidateUsers();
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateUserRequest }) => updateUser(id, request),
    onSuccess: invalidate,
    // Someone else saved first: fetch their version, so reopening the form starts from it.
    onError: (error) => (isConcurrencyConflict(error) ? invalidate() : undefined),
  });
}

export function useResetPasswordMutation() {
  const invalidate = useInvalidateUsers();
  return useMutation({
    mutationFn: ({ id, newPassword }: { id: string; newPassword: string }) => resetPassword(id, { newPassword }),
    onSuccess: invalidate,
  });
}

export type UserStatusAction = 'disable' | 'enable' | 'unlock';

const statusActions = { disable: disableUser, enable: enableUser, unlock: unlockUser } as const;

/** Disable, enable or unlock: one-click actions that return the updated user. */
export function useUserStatusMutation() {
  const invalidate = useInvalidateUsers();
  return useMutation({
    mutationFn: ({ id, action }: { id: string; action: UserStatusAction }) => statusActions[action](id),
    onSuccess: invalidate,
  });
}
