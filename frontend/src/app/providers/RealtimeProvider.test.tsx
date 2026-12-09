import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { AuthContext, type AuthContextValue } from '@app/auth/useAuth';
import { REALTIME_STALE_TIME } from '@shared/api/queryClient';
import { useRealtimeTopic } from '@shared/realtime';
import { FakeConnection, flushPromises } from '@test/realtime/fakeConnection';
import { RealtimeProvider } from './RealtimeProvider';

function authValue(isAuthenticated: boolean): AuthContextValue {
  return {
    status: isAuthenticated ? 'authenticated' : 'anonymous',
    user: null,
    isAuthenticated,
    login: vi.fn(),
    completeLogin: vi.fn(),
    logout: vi.fn(),
    retry: vi.fn(),
  };
}

/** How many times each probe's query ran. */
let fetches: Record<string, number> = {};
beforeEach(() => {
  fetches = {};
});

/** A screen kept current by a topic: shows how many times its query ran and its current staleTime. */
function WarehousesProbe({ topic = 'inventory.warehouses', name = 'warehouses' }: { topic?: string; name?: string }) {
  const { staleTime } = useRealtimeTopic(topic, [[name]]);
  const query = useQuery({ queryKey: [name, 'list'], queryFn: () => Promise.resolve((fetches[name] = (fetches[name] ?? 0) + 1)), staleTime });
  return <p data-testid={name}>{query.data ?? 0}</p>;
}

function setup() {
  const connections: FakeConnection[] = [];
  const createConnection = vi.fn(() => {
    const connection = new FakeConnection();
    connections.push(connection);
    return connection;
  });
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  const tree = (isAuthenticated: boolean, children: ReactNode) => (
    <QueryClientProvider client={queryClient}>
      <AuthContext value={authValue(isAuthenticated)}>
        <RealtimeProvider createConnection={createConnection}>{children}</RealtimeProvider>
      </AuthContext>
    </QueryClientProvider>
  );
  return { connections, createConnection, queryClient, tree };
}

const fetchCount = (name: string) => Number(screen.getByTestId(name).textContent);

describe('RealtimeProvider', () => {
  it('opens no connection while signed out', async () => {
    const { createConnection, tree } = setup();
    render(tree(false, <WarehousesProbe />));
    await flushPromises();

    expect(createConnection).not.toHaveBeenCalled();
    await waitFor(() => expect(fetchCount('warehouses')).toBe(1)); // the screen still works, without realtime
  });

  it('connects on sign-in and closes the connection on sign-out', async () => {
    const { connections, tree } = setup();
    const { rerender } = render(tree(false, <WarehousesProbe />));

    rerender(tree(true, <WarehousesProbe />));
    await waitFor(() => expect(connections.at(-1)?.invocations).toEqual(['Subscribe inventory.warehouses']));
    const connection = connections.at(-1)!;
    expect(connection.start).toHaveBeenCalledOnce();

    rerender(tree(false, <WarehousesProbe />));
    expect(connection.stop).toHaveBeenCalledOnce();
  });

  it('refetches the topic\'s queries on changed, and only those', async () => {
    const { connections, tree } = setup();
    render(
      tree(
        true,
        <>
          <WarehousesProbe />
          <WarehousesProbe topic="sales.warehouses" name="sales" />
        </>,
      ),
    );
    await waitFor(() => expect(connections[0]?.invocations).toHaveLength(2));
    await waitFor(() => expect(fetchCount('warehouses')).toBe(1));
    await waitFor(() => expect(fetchCount('sales')).toBe(1));

    connections[0]!.changed('inventory.warehouses');

    await waitFor(() => expect(fetchCount('warehouses')).toBe(2));
    expect(fetchCount('sales')).toBe(1);
  });

  it('refetches every active query on resync', async () => {
    const { connections, tree } = setup();
    render(
      tree(
        true,
        <>
          <WarehousesProbe />
          <WarehousesProbe topic="sales.warehouses" name="sales" />
        </>,
      ),
    );
    await waitFor(() => expect(fetchCount('sales')).toBe(1));
    await waitFor(() => expect(fetchCount('warehouses')).toBe(1));

    connections[0]!.emit('resync');

    await waitFor(() => expect(fetchCount('warehouses')).toBe(2));
    await waitFor(() => expect(fetchCount('sales')).toBe(2));
  });

  it('subscribes again and refetches after a reconnect', async () => {
    const { connections, tree } = setup();
    render(tree(true, <WarehousesProbe />));
    await waitFor(() => expect(fetchCount('warehouses')).toBe(1));
    const connection = connections[0]!;

    connection.dropped();
    connection.reconnected();

    await waitFor(() => expect(fetchCount('warehouses')).toBe(2));
    expect(connection.invocations).toEqual(['Subscribe inventory.warehouses', 'Subscribe inventory.warehouses']);
  });

  it('shares one subscription between screens and unsubscribes when the last one unmounts', async () => {
    const { connections, tree } = setup();
    const { rerender } = render(
      tree(
        true,
        <>
          <WarehousesProbe />
          <WarehousesProbe name="other" />
        </>,
      ),
    );
    await waitFor(() => expect(connections[0]?.invocations).toEqual(['Subscribe inventory.warehouses']));

    rerender(tree(true, <WarehousesProbe />));
    await flushPromises();
    expect(connections[0]!.invocations).toEqual(['Subscribe inventory.warehouses']);

    rerender(tree(true, null));
    expect(connections[0]!.invocations).toEqual(['Subscribe inventory.warehouses', 'Unsubscribe inventory.warehouses']);
  });

  it('keeps covered data fresh for longer, and forbidden topics quietly on the default', async () => {
    const { connections, queryClient, tree } = setup();
    const debug = vi.spyOn(console, 'debug').mockImplementation(() => undefined);
    render(
      tree(
        true,
        <>
          <WarehousesProbe />
          <WarehousesProbe topic="sales.warehouses" name="sales" />
        </>,
      ),
    );
    await waitFor(() => expect(connections[0]?.invocations).toHaveLength(2));
    connections[0]!.answer = () => Promise.resolve({ status: 'forbidden' });
    // Change → refetch after the subscription was confirmed: the new data is covered.
    connections[0]!.changed('inventory.warehouses');
    await waitFor(() => expect(fetchCount('warehouses')).toBe(2));

    const staleTimeOf = (name: string) => {
      const query = queryClient.getQueryCache().find({ queryKey: [name, 'list'] })!;
      const staleTime = query.observers[0]!.options.staleTime as (q: typeof query) => number;
      return staleTime(query);
    };
    expect(staleTimeOf('warehouses')).toBe(REALTIME_STALE_TIME);

    // A topic the user may not see: answered forbidden on the next connection, no error, default staleTime.
    connections[0]!.dropped();
    connections[0]!.reconnected();
    await waitFor(() => expect(fetchCount('sales')).toBe(2));
    expect(staleTimeOf('sales')).toBe(30_000);
    expect(screen.getByTestId('sales')).toBeInTheDocument();
    expect(debug).toHaveBeenCalledWith('[realtime] sales.warehouses: forbidden');
  });
});
