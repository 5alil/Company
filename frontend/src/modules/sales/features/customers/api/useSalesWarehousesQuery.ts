import { useQuery } from '@tanstack/react-query';
import { listSalesWarehouses } from '@shared/api/generated/sales/sales';
import { useRealtimeTopic } from '@shared/realtime';
import { salesKeys } from '../../../shared/api/queryKeys';
import { salesRealtimeTopics } from '../../../shared/api/realtimeTopics';

/**
 * Warehouses a customer can pick: Sales' copy of Inventory's warehouses, kept current by Kafka. Loaded while the form
 * is open; the `sales.warehouses` topic (subscribed while the page is mounted) refetches it after Sales' copy changed,
 * so a warehouse added in Inventory appears in an open drop-down. Without a confirmed subscription it is refetched
 * every time the form opens.
 */
export function useSalesWarehousesQuery(enabled: boolean) {
  const { staleTime } = useRealtimeTopic(salesRealtimeTopics.warehouses, [salesKeys.warehouses.all()], { fallbackStaleTime: 0 });
  return useQuery({
    queryKey: salesKeys.warehouses.list(),
    queryFn: ({ signal }) => listSalesWarehouses({ signal }),
    enabled,
    staleTime,
  });
}
