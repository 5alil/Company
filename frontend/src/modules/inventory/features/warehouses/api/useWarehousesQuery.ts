import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { listWarehouses } from '@shared/api/generated/inventory/inventory';
import type { ListWarehousesParams } from '@shared/api/generated/inventory/model';
import { useRealtimeTopic } from '@shared/realtime';
import { inventoryKeys } from '../../../shared/api/queryKeys';
import { inventoryRealtimeTopics } from '../../../shared/api/realtimeTopics';

/**
 * One page of warehouses. Keeps the previous page on screen while the next one loads. Kept current by the
 * `inventory.warehouses` topic: a warehouse added, edited or deleted elsewhere (another user, another tab) refetches it.
 */
export function useWarehousesQuery(params: ListWarehousesParams) {
  const { staleTime } = useRealtimeTopic(inventoryRealtimeTopics.warehouses, [inventoryKeys.warehouses.all()]);
  return useQuery({
    queryKey: inventoryKeys.warehouses.list(params),
    queryFn: ({ signal }) => listWarehouses(params, { signal }),
    placeholderData: keepPreviousData,
    staleTime,
  });
}
