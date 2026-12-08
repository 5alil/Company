import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getUserById, listUsers, listUserSessions, revokeUserSession, revokeUserSessions } from '@shared/api/generated/identity/identity';
import type { ListUsersParams } from '@shared/api/generated/identity/model';
import { identityAdminKeys } from '../../../shared/api/queryKeys';

/** Users to pick from (readable with Identity.Sessions.Manage). */
export function useSessionUsersQuery(params: ListUsersParams, enabled: boolean) {
  return useQuery({
    queryKey: identityAdminKeys.users.list(params),
    queryFn: ({ signal }) => listUsers(params, { signal }),
    placeholderData: keepPreviousData,
    enabled,
  });
}

export function useSessionUserQuery(userId: string | null) {
  return useQuery({
    queryKey: identityAdminKeys.users.detail(userId ?? ''),
    queryFn: ({ signal }) => getUserById(userId!, { signal }),
    enabled: userId !== null,
  });
}

/** The user's sessions, newest first. */
export function useSessionsQuery(userId: string | null) {
  return useQuery({
    queryKey: identityAdminKeys.sessions.ofUser(userId ?? ''),
    queryFn: ({ signal }) => listUserSessions(userId!, { signal }),
    enabled: userId !== null,
  });
}

export function useRevokeSessionMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ userId, sessionId }: { userId: string; sessionId: string }) => revokeUserSession(userId, sessionId),
    onSuccess: (_, { userId }) => queryClient.invalidateQueries({ queryKey: identityAdminKeys.sessions.ofUser(userId) }),
  });
}

export function useRevokeAllSessionsMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (userId: string) => revokeUserSessions(userId),
    onSuccess: (_, userId) => queryClient.invalidateQueries({ queryKey: identityAdminKeys.sessions.ofUser(userId) }),
  });
}
