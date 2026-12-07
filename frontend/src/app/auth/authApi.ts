import { httpRequestAbsolute } from '@shared/api/httpClient';
import type { StoredToken } from '@shared/auth/tokenStorage';
import { env } from '@shared/config/env';

/**
 * Calls to the Web.Bff (YARP) auth endpoints.
 *
 * CONTRACT TO AGREE WITH BACKEND (Web.Bff has no auth routes yet):
 *   GET  {auth}/login?returnUrl=&state=   browser redirect to SSO, comes back to /auth/callback?code=&state=
 *   POST {auth}/token   { code }          → { accessToken, expiresIn }   (seconds)
 *   GET  {auth}/me                        → CurrentUser
 *   POST {auth}/logout                    ends the server session (204)
 */

export interface CurrentUser {
  id: string;
  name: string;
  email: string;
  /** Permission strings as the backend defines them: `Sales.Orders.Approve`. */
  permissions: string[];
}

interface TokenResponse {
  accessToken: string;
  expiresIn: number;
}

export const authKeys = {
  me: ['auth', 'me'] as const,
};

export const authApi = {
  /** Leaves the SPA. `returnTo` is the in-app path to land on after login; it travels as `state`. */
  redirectToLogin(returnTo: string) {
    const callback = `${window.location.origin}/auth/callback`;
    const state = encodeURIComponent(returnTo);
    const url = env.apiMocking
      ? `/auth/callback?code=dev-mock-code&state=${state}`
      : `${env.authBaseUrl}/login?returnUrl=${encodeURIComponent(callback)}&state=${state}`;
    window.location.assign(url);
  },

  async exchangeCode(code: string): Promise<StoredToken> {
    const response = await httpRequestAbsolute<TokenResponse>(`${env.authBaseUrl}/token`, {
      method: 'POST',
      body: JSON.stringify({ code }),
      anonymous: true,
      credentials: 'include',
    });
    return { accessToken: response.accessToken, expiresAt: Date.now() + response.expiresIn * 1000 };
  },

  me(signal?: AbortSignal): Promise<CurrentUser> {
    return httpRequestAbsolute<CurrentUser>(`${env.authBaseUrl}/me`, { signal });
  },

  async logout(): Promise<void> {
    await httpRequestAbsolute<void>(`${env.authBaseUrl}/logout`, { method: 'POST', credentials: 'include' });
  },
};
