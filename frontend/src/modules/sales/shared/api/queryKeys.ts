/**
 * Query key factory for the sales module, used for cache invalidation:
 * queryClient.invalidateQueries({ queryKey: salesKeys.customers.lists() })
 */
export const salesKeys = {
  all: ['sales'] as const,
  customers: {
    all: () => [...salesKeys.all, 'customers'] as const,
    lists: () => [...salesKeys.customers.all(), 'list'] as const,
    list: (filters: object) => [...salesKeys.customers.lists(), filters] as const,
    details: () => [...salesKeys.customers.all(), 'detail'] as const,
    detail: (id: string) => [...salesKeys.customers.details(), id] as const,
  },
};
