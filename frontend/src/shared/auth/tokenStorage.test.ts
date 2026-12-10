/* eslint-disable no-restricted-globals -- this test checks what tokenStorage leaves in localStorage. */
// Round-3 C-02: the access token is kept in memory only.
describe('tokenStorage', () => {
  beforeEach(() => {
    vi.resetModules();
    localStorage.clear();
  });

  it('keeps the token in memory and writes nothing to localStorage', async () => {
    const { tokenStorage } = await import('./tokenStorage');

    await tokenStorage.save({ accessToken: 'abc', expiresAt: Date.now() + 10 * 60_000 });

    expect((await tokenStorage.get())?.accessToken).toBe('abc');
    expect(localStorage.length).toBe(0);
  });

  it('forgets a token that expires within 30 seconds', async () => {
    const { tokenStorage } = await import('./tokenStorage');

    await tokenStorage.save({ accessToken: 'abc', expiresAt: Date.now() + 20_000 });

    expect(await tokenStorage.get()).toBeNull();
  });

  it('removes the copy an older version kept in localStorage', async () => {
    localStorage.setItem('company.session', 'old-encrypted-session');

    await import('./tokenStorage');

    expect(localStorage.getItem('company.session')).toBeNull();
  });

  it('starts empty after a reload (a new module instance)', async () => {
    const first = await import('./tokenStorage');
    await first.tokenStorage.save({ accessToken: 'abc', expiresAt: Date.now() + 10 * 60_000 });

    vi.resetModules();
    const second = await import('./tokenStorage');

    expect(await second.tokenStorage.get()).toBeNull();
  });
});
