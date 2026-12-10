import { useState } from 'react';

/**
 * `Idempotency-Key` on create requests (round-3 B-03, backend BB.Web `WithIdempotency`). One key per submit, and the
 * same key while the same values are sent again: pressing Save again after a timeout or a network error then gets the
 * first request's answer instead of creating the record twice. Other values, or a create that succeeded, start a new
 * key (a new key with the same values is a deliberate second record).
 */
export const IDEMPOTENCY_HEADER = 'Idempotency-Key';

export interface IdempotencyKeys {
  /** Headers for a submit of `body`: the previous key if `body` is unchanged since the last submit, else a new one. */
  headersFor(body: unknown): Record<string, string>;
  /** Call after a successful create: the next submit is a new request. */
  reset(): void;
}

export function createIdempotencyKeys(newKey: () => string = () => crypto.randomUUID()): IdempotencyKeys {
  let last: { body: string; key: string } | null = null;
  return {
    headersFor(body) {
      const json = JSON.stringify(body);
      if (last?.body !== json) last = { body: json, key: newKey() };
      return { [IDEMPOTENCY_HEADER]: last.key };
    },
    reset() {
      last = null;
    },
  };
}

/** One key set per create mutation (per form), kept across renders. */
export function useIdempotencyKeys(): IdempotencyKeys {
  const [keys] = useState(() => createIdempotencyKeys());
  return keys;
}
