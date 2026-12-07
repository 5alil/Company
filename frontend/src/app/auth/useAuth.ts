import { createContext, use } from 'react';
import type { CurrentUser } from './authApi';

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'error';

export interface AuthContextValue {
  status: AuthStatus;
  user: CurrentUser | null;
  isAuthenticated: boolean;
  /** Redirects to SSO. `returnTo` defaults to the current path. */
  login: (returnTo?: string) => void;
  /** Exchanges the SSO code for an app token and stores it. */
  completeLogin: (code: string) => Promise<void>;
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
