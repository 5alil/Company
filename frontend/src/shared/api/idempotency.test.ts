import { createIdempotencyKeys, IDEMPOTENCY_HEADER } from './idempotency';

describe('idempotency keys', () => {
  const sequence = () => {
    let n = 0;
    return () => `key-${++n}`;
  };

  it('sends the same key again for the same values', () => {
    const keys = createIdempotencyKeys(sequence());

    expect(keys.headersFor({ name: 'A' })[IDEMPOTENCY_HEADER]).toBe('key-1');
    expect(keys.headersFor({ name: 'A' })[IDEMPOTENCY_HEADER]).toBe('key-1');
  });

  it('starts a new key when the values change', () => {
    const keys = createIdempotencyKeys(sequence());

    keys.headersFor({ name: 'A' });

    expect(keys.headersFor({ name: 'B' })[IDEMPOTENCY_HEADER]).toBe('key-2');
  });

  it('starts a new key after a successful create, even for the same values', () => {
    const keys = createIdempotencyKeys(sequence());

    keys.headersFor({ name: 'A' });
    keys.reset();

    expect(keys.headersFor({ name: 'A' })[IDEMPOTENCY_HEADER]).toBe('key-2');
  });
});
