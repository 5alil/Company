import { decrypt, encrypt } from './crypto';

/**
 * The only file that touches the app token or localStorage.
 * Imported only by shared/api/httpClient.ts and app/auth/* (enforced by ESLint).
 */

const STORAGE_KEY = 'company.session';

export interface StoredToken {
  accessToken: string;
  /** Epoch milliseconds. */
  expiresAt: number;
}

let cache: StoredToken | null | undefined;

function isExpired(token: StoredToken) {
  // 30s skew so a request does not leave with a token that expires on the way.
  return Date.now() >= token.expiresAt - 30_000;
}

export const tokenStorage = {
  async get(): Promise<StoredToken | null> {
    if (cache === undefined) {
      const raw = localStorage.getItem(STORAGE_KEY);
      cache = null;
      if (raw) {
        try {
          cache = JSON.parse(await decrypt(raw)) as StoredToken;
        } catch {
          localStorage.removeItem(STORAGE_KEY);
        }
      }
    }
    if (cache && isExpired(cache)) {
      await tokenStorage.clear();
      return null;
    }
    return cache;
  },

  async save(token: StoredToken): Promise<void> {
    localStorage.setItem(STORAGE_KEY, await encrypt(JSON.stringify(token)));
    cache = token;
  },

  async clear(): Promise<void> {
    localStorage.removeItem(STORAGE_KEY);
    cache = null;
  },
};
