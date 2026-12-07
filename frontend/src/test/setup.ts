import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { setupServer } from 'msw/node';
import { i18n } from '@shared/i18n/config';
import { handlers } from './msw/handlers';

/** MSW server shared by all tests. Override per test with `server.use(...)`. */
export const server = setupServer(...handlers);

beforeAll(async () => {
  server.listen({ onUnhandledFrame: 'error' });
  await i18n.changeLanguage('en');
});

afterEach(() => {
  cleanup();
  server.resetHandlers();
});

afterAll(() => server.close());
