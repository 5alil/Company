export interface RetryPolicyOptions {
  /** Delay before the first retry, before jitter. */
  initialDelayMs?: number;
  /** Cap of the exponential part. */
  maxDelayMs?: number;
  /** Returns a number in [0, 1). Injected by tests. */
  random?: () => number;
}

/**
 * Reconnect delays: exponential from 1 s, capped at 30 s, plus random jitter, forever (never gives up). The jitter
 * window is half the delay and at least the initial delay (1–2 s, 2–3 s, 4–6 s, 8–12 s, 16–24 s, then 30–45 s), so the
 * clients of a Notification pod that stops do not all come back at the same moment.
 */
export function reconnectDelay(retryCount: number, { initialDelayMs = 1_000, maxDelayMs = 30_000, random = Math.random }: RetryPolicyOptions = {}): number {
  const exponential = Math.min(maxDelayMs, initialDelayMs * 2 ** Math.min(retryCount, 30));
  const jitter = random() * Math.max(initialDelayMs, exponential / 2);
  return Math.round(exponential + jitter);
}

/** SignalR's `IRetryPolicy` shape: `null` would stop reconnecting, so it is never returned. */
export function jitteredBackoff(options?: RetryPolicyOptions) {
  return {
    nextRetryDelayInMilliseconds: ({ previousRetryCount }: { previousRetryCount: number }) => reconnectDelay(previousRetryCount, options),
  };
}
