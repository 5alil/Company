import { createContext, use } from 'react';
import type { CallbackParams, CurrentUser } from './authApi';

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'error';

export interface AuthContextValue {
  status: AuthStatus;
  user: CurrentUser | null;
  isAuthenticated: boolean;
  /** Starts a sign-in (Web.Bff → Identity → login page). `returnTo` defaults to the current path. */
  login: (returnTo?: string) => void;
  /** Exchanges the code from /auth/callback for an access token (the refresh token stays in Web.Bff's cookie). */
  completeLogin: (params: CallbackParams) => Promise<void>;
  /** Ends the session and leaves to the logged-out page (full reload clears all in-memory state). */
  logout: () => Promise<void>;
  /** Retries loading the current user after an 'error' status. */
  retry: () => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const value = use(AuthContext);
  if (!value) throw new Error('useAuth must be used inside <AuthProvider>');
  return value;
}
