import { vi } from 'vitest';
import type { RealtimeChange, RealtimeConnection, SubscribeResult } from '@shared/realtime';

type Handler = (...args: unknown[]) => void;

/**
 * Stands in for SignalR's HubConnection in tests (MSW does not proxy WebSockets). Records what the client sends and
 * lets the test play the server: answers, events, a dropped and restored connection, a close.
 */
export class FakeConnection implements RealtimeConnection {
  private readonly handlers = new Map<string, Handler[]>();
  private readonly reconnectingCallbacks: Array<(error?: Error) => void> = [];
  private readonly reconnectedCallbacks: Array<(connectionId?: string) => void> = [];
  private readonly closeCallbacks: Array<(error?: Error) => void> = [];

  /** Every invoke as `Method topic`, in order. */
  readonly invocations: string[] = [];
  /** The server's answer to Subscribe / Unsubscribe; override per test. */
  answer: (method: string, topic: string) => Promise<SubscribeResult> = () => Promise.resolve({ status: 'ok' });
  /** What start() does; override to make it fail. */
  startBehaviour: () => Promise<void> = () => Promise.resolve();

  readonly start = vi.fn(() => this.startBehaviour());
  readonly stop = vi.fn(() => Promise.resolve());

  invoke<T = unknown>(methodName: string, ...args: unknown[]): Promise<T> {
    const topic = String(args[0]);
    this.invocations.push(`${methodName} ${topic}`);
    return this.answer(methodName, topic) as Promise<T>;
  }

  on(methodName: string, handler: Handler): void {
    this.handlers.set(methodName, [...(this.handlers.get(methodName) ?? []), handler]);
  }

  onreconnecting(callback: (error?: Error) => void): void {
    this.reconnectingCallbacks.push(callback);
  }

  onreconnected(callback: (connectionId?: string) => void): void {
    this.reconnectedCallbacks.push(callback);
  }

  onclose(callback: (error?: Error) => void): void {
    this.closeCallbacks.push(callback);
  }

  /** The server sends an event. */
  emit(event: string, ...args: unknown[]): void {
    this.handlers.get(event)?.forEach((handler) => handler(...args));
  }

  changed(topic: string, change: Partial<RealtimeChange> = {}): void {
    this.emit('changed', { topic, entityType: 'Warehouse', entityId: '42', kind: 'Updated', occurredAt: new Date().toISOString(), ...change });
  }

  /** The connection dropped; SignalR is retrying. */
  dropped(): void {
    this.reconnectingCallbacks.forEach((callback) => callback(new Error('dropped')));
  }

  /** SignalR reconnected (new connection id, no groups). */
  reconnected(): void {
    this.reconnectedCallbacks.forEach((callback) => callback('new-id'));
  }

  /** Closed for good (no automatic reconnect). */
  closed(): void {
    this.closeCallbacks.forEach((callback) => callback(new Error('closed')));
  }
}

/** Lets pending promise callbacks run (real timers). */
export const flushPromises = () => new Promise<void>((resolve) => setTimeout(resolve, 0));
