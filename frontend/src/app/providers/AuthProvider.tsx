import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { authApi, authKeys } from '@app/auth/authApi';
import { AuthContext, type AuthContextValue, type AuthStatus } from '@app/auth/useAuth';
import { onUnauthorized } from '@shared/api/httpClient';
import { isApiError } from '@shared/api/problemDetails';
import { PermissionsProvider } from '@shared/auth/permissions';
import { tokenStorage } from '@shared/auth/tokenStorage';

const NO_PERMISSIONS: string[] = [];

/** Current user + authenticated state. Also feeds the permissions context used by <Can>. */
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  // null = still reading the token from encrypted storage.
  const [hasToken, setHasToken] = useState<boolean | null>(null);

  useEffect(() => {
    let active = true;
    void tokenStorage.get().then((token) => active && setHasToken(Boolean(token)));
    return () => {
      active = false;
    };
  }, []);

  useEffect(
    () =>
      onUnauthorized(() => {
        setHasToken(false);
        queryClient.clear();
      }),
    [queryClient],
  );

  const {
    data: user,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: authKeys.me,
    queryFn: ({ signal }) => authApi.me(signal),
    enabled: hasToken === true,
    staleTime: 5 * 60_000,
    retry: false,
  });

  const login = useCallback((returnTo?: string) => {
    authApi.redirectToLogin(returnTo ?? `${window.location.pathname}${window.location.search}`);
  }, []);

  const completeLogin = useCallback(
    async (code: string) => {
      await tokenStorage.save(await authApi.exchangeCode(code));
      await queryClient.invalidateQueries({ queryKey: authKeys.me });
      setHasToken(true);
    },
    [queryClient],
  );

  const logout = useCallback(async () => {
    try {
      await authApi.logout();
    } catch {
      // The local session is cleared regardless.
    }
    await tokenStorage.clear();
    queryClient.clear();
    window.location.replace('/auth/logged-out');
  }, [queryClient]);

  const status: AuthStatus = (() => {
    if (hasToken === null) return 'loading';
    if (!hasToken) return 'anonymous';
    if (user) return 'authenticated';
    if (isError) return isApiError(error) && error.isUnauthorized ? 'anonymous' : 'error';
    return 'loading';
  })();

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      user: user ?? null,
      isAuthenticated: status === 'authenticated',
      login,
      completeLogin,
      logout,
      retry: () => void refetch(),
    }),
    [status, user, login, completeLogin, logout, refetch],
  );

  return (
    <AuthContext value={value}>
      <PermissionsProvider permissions={user?.permissions ?? NO_PERMISSIONS}>{children}</PermissionsProvider>
    </AuthContext>
  );
}
