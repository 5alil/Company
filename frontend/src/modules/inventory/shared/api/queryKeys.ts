/** Query key factory for the inventory module; mutations invalidate through these keys. */
export const inventoryKeys = {
  all: ['inventory'] as const,
  warehouses: {
    all: () => [...inventoryKeys.all, 'warehouses'] as const,
    lists: () => [...inventoryKeys.warehouses.all(), 'list'] as const,
    list: (filters: object) => [...inventoryKeys.warehouses.lists(), filters] as const,
    details: () => [...inventoryKeys.warehouses.all(), 'detail'] as const,
    detail: (id: string) => [...inventoryKeys.warehouses.details(), id] as const,
  },
};
