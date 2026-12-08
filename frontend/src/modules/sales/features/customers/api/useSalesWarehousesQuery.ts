import { useQuery } from '@tanstack/react-query';
import { listSalesWarehouses } from '@shared/api/generated/sales/sales';
import { salesKeys } from '../../../shared/api/queryKeys';

/**
 * Warehouses a customer can pick: Sales' copy of Inventory's warehouses, kept current by Kafka.
 * Nothing on this screen changes them (Inventory does), so the list is refetched every time the form opens.
 */
export function useSalesWarehousesQuery(enabled: boolean) {
  return useQuery({
    queryKey: salesKeys.warehouses.list(),
    queryFn: ({ signal }) => listSalesWarehouses({ signal }),
    enabled,
    staleTime: 0,
  });
}
