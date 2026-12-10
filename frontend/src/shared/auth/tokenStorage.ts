/**
 * The only file that touches the app token (and the only one allowed to touch localStorage, which it now only cleans).
 * Imported only by shared/api/httpClient.ts and app/auth/* (enforced by ESLint).
 *
 * Round-3 C-02: the access token lives in memory only. Nothing is written to localStorage or IndexedDB, so a script in
 * the page finds no token at rest. A reload (or a new tab) starts with no token and httpClient gets one from
 * POST /bff/auth/refresh, which uses Web.Bff's HttpOnly refresh cookie (AuthProvider does it on start). Tabs that
 * refresh at once share one rotation through Web.Bff's RefreshCoordinator.
 */

/** Where the token was kept before round 3: removed on start so an old copy does not stay on the machine. */
const LEGACY_STORAGE_KEY = 'company.session';
const LEGACY_KEY_DATABASE = 'company-auth';

export interface StoredToken {
  accessToken: string;
  /** Epoch milliseconds. */
  expiresAt: number;
}

let current: StoredToken | null = null;

function isExpired(token: StoredToken) {
  // 30s skew so a request does not leave with a token that expires on the way.
  return Date.now() >= token.expiresAt - 30_000;
}

function removeLegacyCopies() {
  try {
    localStorage.removeItem(LEGACY_STORAGE_KEY);
    // The encryption key of the old localStorage copy; harmless when it does not exist.
    if (typeof indexedDB !== 'undefined') indexedDB.deleteDatabase(LEGACY_KEY_DATABASE);
  } catch {
    // Storage may be blocked (private mode, policy): nothing to clean then.
  }
}

removeLegacyCopies();

export const tokenStorage = {
  // Async like before, so callers keep one contract whatever the storage.
  async get(): Promise<StoredToken | null> {
    if (current && isExpired(current)) current = null;
    return current;
  },

  async save(token: StoredToken): Promise<void> {
    current = token;
  },

  async clear(): Promise<void> {
    current = null;
  },
};
