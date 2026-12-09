import { FakeConnection, flushPromises } from '@test/realtime/fakeConnection';
import type { SubscribeResult } from './contract';
import { RealtimeClient, type RealtimeClientOptions } from './realtimeClient';
import { jitteredBackoff, reconnectDelay } from './retryPolicy';

function setup(options: Partial<RealtimeClientOptions> = {}, prepare: (connection: FakeConnection) => void = () => undefined) {
  const connections: FakeConnection[] = [];
  const onResync = vi.fn();
  const onSubscribeResult = vi.fn();
  const client = new RealtimeClient({
    createConnection: () => {
      const connection = new FakeConnection();
      prepare(connection);
      connections.push(connection);
      return connection;
    },
    onResync,
    onSubscribeResult,
    retryDelay: () => 1_000,
    ...options,
  });
  return { client, connections, onResync, onSubscribeResult, connection: () => connections.at(-1)! };
}

describe('RealtimeClient', () => {
  it('sends one Subscribe per topic however many listeners share it, and Unsubscribe when the last one leaves', async () => {
    const { client, connection } = setup();
    client.start();
    await flushPromises();

    const leaveA = client.subscribe('inventory.warehouses', vi.fn());
    const leaveB = client.subscribe('inventory.warehouses', vi.fn());
    await flushPromises();
    expect(connection().invocations).toEqual(['Subscribe inventory.warehouses']);
    expect(client.listenerCount('inventory.warehouses')).toBe(2);

    leaveA();
    leaveA(); // a second call of the same function changes nothing
    expect(connection().invocations).toEqual(['Subscribe inventory.warehouses']);

    leaveB();
    expect(connection().invocations).toEqual(['Subscribe inventory.warehouses', 'Unsubscribe inventory.warehouses']);
    expect(client.listenerCount('inventory.warehouses')).toBe(0);

    client.subscribe('inventory.warehouses', vi.fn());
    await flushPromises();
    expect(connection().invocations.at(-1)).toBe('Subscribe inventory.warehouses');
  });

  it('subscribes topics registered before the connection was up once it is', async () => {
    const { client, connection } = setup();
    client.subscribe('inventory.warehouses', vi.fn());
    client.subscribe('sales.warehouses', vi.fn());
    client.start();
    await flushPromises();

    expect(connection().invocations).toEqual(['Subscribe inventory.warehouses', 'Subscribe sales.warehouses']);
    expect(client.state).toBe('connected');
    expect(client.topicStatus('sales.warehouses')).toBe('ok');
  });

  it('passes changed messages to the listeners of their topic only', async () => {
    const { client, connection } = setup();
    const inventory = vi.fn();
    const sales = vi.fn();
    client.subscribe('inventory.warehouses', inventory);
    client.subscribe('sales.warehouses', sales);
    client.start();
    await flushPromises();

    connection().changed('inventory.warehouses', { entityId: '7', kind: 'Created' });

    expect(inventory).toHaveBeenCalledWith(expect.objectContaining({ topic: 'inventory.warehouses', entityId: '7', kind: 'Created' }));
    expect(sales).not.toHaveBeenCalled();
  });

  it('keeps calling the other listeners when one throws', async () => {
    const { client, connection } = setup();
    const after = vi.fn();
    client.subscribe('inventory.warehouses', () => {
      throw new Error('boom');
    });
    client.subscribe('inventory.warehouses', after);
    client.start();
    await flushPromises();

    connection().changed('inventory.warehouses');
    expect(after).toHaveBeenCalledOnce();
  });

  it('asks for a refetch of everything on resync', async () => {
    const { client, connection, onResync } = setup();
    client.start();
    await flushPromises();

    connection().emit('resync');
    expect(onResync).toHaveBeenCalledOnce();
  });

  it('subscribes every active topic again after a reconnect, then asks for a refetch', async () => {
    const { client, connection, onResync } = setup();
    client.subscribe('inventory.warehouses', vi.fn());
    const leave = client.subscribe('sales.warehouses', vi.fn());
    client.start();
    await flushPromises();
    leave();
    expect(onResync).not.toHaveBeenCalled(); // the first connection is not a recovery

    connection().dropped();
    expect(client.state).toBe('reconnecting');
    expect(client.topicStatus('inventory.warehouses')).toBe('pending');

    // Answer the new Subscribe only when the test says so, to see the order.
    let answer!: (result: SubscribeResult) => void;
    connection().answer = () => new Promise((resolve) => (answer = resolve));
    connection().invocations.length = 0;
    connection().reconnected();
    await flushPromises();

    expect(connection().invocations).toEqual(['Subscribe inventory.warehouses']); // not the topic nobody listens to
    expect(onResync).not.toHaveBeenCalled();
    answer({ status: 'ok' });
    await flushPromises();
    expect(onResync).toHaveBeenCalledOnce();
    expect(client.topicStatus('inventory.warehouses')).toBe('ok');
  });

  it('handles a forbidden or unknown topic quietly: no error, not covered, still listening', async () => {
    const { client, connection, onSubscribeResult } = setup();
    client.start();
    await flushPromises();
    connection().answer = (_method, topic) => Promise.resolve({ status: topic === 'inventory.warehouses' ? 'forbidden' : 'unknown' });

    client.subscribe('inventory.warehouses', vi.fn());
    client.subscribe('nope.things', vi.fn());
    await flushPromises();

    expect(client.topicStatus('inventory.warehouses')).toBe('forbidden');
    expect(client.topicStatus('nope.things')).toBe('unknown');
    expect(onSubscribeResult).toHaveBeenCalledWith('inventory.warehouses', 'forbidden');
    expect(client.isCovered('inventory.warehouses', Date.now())).toBe(false);
    expect(client.listenerCount('inventory.warehouses')).toBe(1);
  });

  it('treats a failed Subscribe call as not subscribed without throwing', async () => {
    const { client, connection } = setup();
    client.start();
    await flushPromises();
    connection().answer = () => Promise.reject(new Error('hub error'));

    client.subscribe('inventory.warehouses', vi.fn());
    await flushPromises();

    expect(client.topicStatus('inventory.warehouses')).toBe('error');
  });

  it('counts data as covered only when it arrived after the subscription was confirmed', async () => {
    let now = 1_000;
    const { client, connection } = setup({ now: () => now });
    client.subscribe('inventory.warehouses', vi.fn());
    expect(client.isCovered('inventory.warehouses', 5_000)).toBe(false); // not connected

    client.start();
    await flushPromises();
    expect(client.isCovered('inventory.warehouses', 999)).toBe(false); // loaded before the subscription
    expect(client.isCovered('inventory.warehouses', 1_000)).toBe(true);

    connection().dropped();
    expect(client.isCovered('inventory.warehouses', 5_000)).toBe(false);

    now = 9_000;
    connection().reconnected();
    await flushPromises();
    expect(client.isCovered('inventory.warehouses', 5_000)).toBe(false);
    expect(client.isCovered('inventory.warehouses', 9_000)).toBe(true);
  });

  it('retries a failed start with the retry delays until stopped', async () => {
    vi.useFakeTimers();
    try {
      const retryDelay = vi.fn((count: number) => (count + 1) * 1_000);
      const { client, connection } = setup({ retryDelay }, (fake) => {
        fake.startBehaviour = () => Promise.reject(new Error('down'));
      });
      client.start();
      await vi.advanceTimersByTimeAsync(0);
      expect(client.state).toBe('connecting');

      await vi.advanceTimersByTimeAsync(1_000);
      await vi.advanceTimersByTimeAsync(2_000);
      expect(retryDelay.mock.calls.map(([count]) => count)).toEqual([0, 1, 2]);

      connection().startBehaviour = () => Promise.resolve();
      await vi.advanceTimersByTimeAsync(3_000);
      expect(client.state).toBe('connected');

      client.stop();
      expect(connection().stop).toHaveBeenCalled();
      expect(client.state).toBe('stopped');
    } finally {
      vi.useRealTimers();
    }
  });

  it('starts again after the connection closed for good, re-subscribes and asks for a refetch', async () => {
    vi.useFakeTimers();
    try {
      const { client, connection, onResync } = setup();
      client.subscribe('inventory.warehouses', vi.fn());
      client.start();
      await vi.advanceTimersByTimeAsync(0);
      connection().invocations.length = 0;

      connection().closed();
      expect(client.state).toBe('connecting');
      await vi.advanceTimersByTimeAsync(1_000);

      expect(connection().start).toHaveBeenCalledTimes(2);
      expect(connection().invocations).toEqual(['Subscribe inventory.warehouses']);
      expect(onResync).toHaveBeenCalledOnce();
    } finally {
      vi.useRealTimers();
    }
  });

  it('ignores the old connection after stop and opens a new one on the next start', async () => {
    const { client, connections, onResync } = setup();
    const listener = vi.fn();
    client.subscribe('inventory.warehouses', listener);
    client.start();
    await flushPromises();
    client.stop();

    const old = connections[0]!;
    old.changed('inventory.warehouses');
    old.closed();
    expect(listener).toHaveBeenCalledOnce(); // dispatch is by topic; the closed connection does not restart
    expect(client.state).toBe('stopped');

    client.start();
    await flushPromises();
    expect(connections).toHaveLength(2);
    expect(connections[1]!.invocations).toEqual(['Subscribe inventory.warehouses']);
    expect(onResync).not.toHaveBeenCalled(); // a new session, not a recovery
  });
});

describe('reconnect delays', () => {
  it('grow from 1 s to a 30 s cap, plus jitter', () => {
    const low = (count: number) => reconnectDelay(count, { random: () => 0 });
    const high = (count: number) => reconnectDelay(count, { random: () => 0.999_999 });

    expect([0, 1, 2, 3, 4, 5, 6, 50].map(low)).toEqual([1_000, 2_000, 4_000, 8_000, 16_000, 30_000, 30_000, 30_000]);
    expect(high(0)).toBe(2_000);
    expect(high(1)).toBe(3_000);
    expect(high(10)).toBe(45_000);
  });

  it('never gives up', () => {
    const policy = jitteredBackoff();
    for (const previousRetryCount of [0, 10, 1_000, 1_000_000]) {
      expect(policy.nextRetryDelayInMilliseconds({ previousRetryCount })).toBeGreaterThanOrEqual(1_000);
    }
  });
});
