import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { listWarehouses } from '@shared/api/generated/inventory/inventory';
import type { ListWarehousesParams } from '@shared/api/generated/inventory/model';
import { inventoryKeys } from '../../../shared/api/queryKeys';

/** One page of warehouses. Keeps the previous page on screen while the next one loads. */
export function useWarehousesQuery(params: ListWarehousesParams) {
  return useQuery({
    queryKey: inventoryKeys.warehouses.list(params),
    queryFn: ({ signal }) => listWarehouses(params, { signal }),
    placeholderData: keepPreviousData,
  });
}
