import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createWarehouse, deleteWarehouse, updateWarehouse } from '@shared/api/generated/inventory/inventory';
import type { WarehouseRequest } from '@shared/api/generated/inventory/model';
import { useIdempotencyKeys } from '@shared/api/idempotency';
import { isConcurrencyConflict } from '@shared/api/problemDetails';
import { inventoryKeys } from '../../../shared/api/queryKeys';

/** Create, update and delete. Each one refreshes every warehouses list on success. */

export function useCreateWarehouseMutation() {
  const queryClient = useQueryClient();
  // Pressing Save again after a lost answer sends the same key: one warehouse (round-3 B-03).
  const keys = useIdempotencyKeys();
  return useMutation({
    mutationFn: (request: WarehouseRequest) => createWarehouse(request, { headers: keys.headersFor(request) }),
    onSuccess: () => {
      keys.reset();
      return queryClient.invalidateQueries({ queryKey: inventoryKeys.warehouses.lists() });
    },
  });
}

export function useUpdateWarehouseMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: WarehouseRequest }) => updateWarehouse(id, request),
    onSuccess: (warehouse) =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: inventoryKeys.warehouses.lists() }),
        queryClient.invalidateQueries({ queryKey: inventoryKeys.warehouses.detail(warehouse.id) }),
      ]),
    // Someone else saved first: fetch their version, so reopening the form starts from it.
    onError: (error) => (isConcurrencyConflict(error) ? queryClient.invalidateQueries({ queryKey: inventoryKeys.warehouses.all() }) : undefined),
  });
}

export function useDeleteWarehouseMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => deleteWarehouse(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: inventoryKeys.warehouses.lists() }),
  });
}
