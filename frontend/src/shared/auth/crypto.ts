/**
 * Web Crypto helpers for tokenStorage.ts only.
 *
 * The AES-GCM key is generated in the browser as non-extractable and kept in IndexedDB:
 * script code can use it to encrypt/decrypt but can never read the raw key bytes.
 * This raises the bar against casual token theft from localStorage dumps; it does NOT protect
 * against XSS running in the page (that code can call decrypt too).
 */

const DB_NAME = 'company-auth';
const STORE = 'keys';
const KEY_ID = 'token-key';

function openDb(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, 1);
    request.onupgradeneeded = () => request.result.createObjectStore(STORE);
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error ?? new Error('IndexedDB open failed'));
  });
}

function runStore<T>(mode: IDBTransactionMode, action: (store: IDBObjectStore) => IDBRequest): Promise<T> {
  return openDb().then(
    (db) =>
      new Promise<T>((resolve, reject) => {
        const tx = db.transaction(STORE, mode);
        const request = action(tx.objectStore(STORE));
        tx.oncomplete = () => {
          db.close();
          resolve(request.result as T);
        };
        tx.onerror = () => {
          db.close();
          reject(tx.error ?? new Error('IndexedDB transaction failed'));
        };
      }),
  );
}

let keyPromise: Promise<CryptoKey> | null = null;

async function loadOrCreateKey(): Promise<CryptoKey> {
  const existing = await runStore<CryptoKey | undefined>('readonly', (store) => store.get(KEY_ID));
  if (existing) return existing;

  const key = await crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
  await runStore('readwrite', (store) => store.put(key, KEY_ID));
  return key;
}

function getKey(): Promise<CryptoKey> {
  keyPromise ??= loadOrCreateKey().catch((error: unknown) => {
    keyPromise = null;
    throw error;
  });
  return keyPromise;
}

const toBase64 = (bytes: Uint8Array) => btoa(String.fromCharCode(...bytes));
const fromBase64 = (value: string) => Uint8Array.from(atob(value), (char) => char.charCodeAt(0));

/** Returns `<iv>.<ciphertext>` in base64. */
export async function encrypt(plainText: string): Promise<string> {
  const iv = crypto.getRandomValues(new Uint8Array(12));
  const cipher = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, await getKey(), new TextEncoder().encode(plainText));
  return `${toBase64(iv)}.${toBase64(new Uint8Array(cipher))}`;
}

export async function decrypt(payload: string): Promise<string> {
  const [iv, data] = payload.split('.');
  if (!iv || !data) throw new Error('Malformed encrypted payload');
  const plain = await crypto.subtle.decrypt({ name: 'AES-GCM', iv: fromBase64(iv) }, await getKey(), fromBase64(data));
  return new TextDecoder().decode(plain);
}
