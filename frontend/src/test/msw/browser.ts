import { setupWorker } from 'msw/browser';
import { handlers } from './handlers';

/** Dev-only: started from main.tsx when VITE_API_MOCKING=true. Unmocked requests go to the real network. */
export async function startMockWorker() {
  await setupWorker(...handlers).start({ onUnhandledFrame: 'bypass', quiet: true });
}
