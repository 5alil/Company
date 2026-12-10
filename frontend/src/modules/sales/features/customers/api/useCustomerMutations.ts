import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createCustomer, deleteCustomer, updateCustomer } from '@shared/api/generated/sales/sales';
import type { CustomerRequest } from '@shared/api/generated/sales/model';
import { useIdempotencyKeys } from '@shared/api/idempotency';
import { isConcurrencyConflict } from '@shared/api/problemDetails';
import { salesKeys } from '../../../shared/api/queryKeys';

/** Create, update and delete. Each one refreshes every customers list on success. */

export function useCreateCustomerMutation() {
  const queryClient = useQueryClient();
  // Pressing Save again after a lost answer sends the same key: one customer (round-3 B-03).
  const keys = useIdempotencyKeys();
  return useMutation({
    mutationFn: (request: CustomerRequest) => createCustomer(request, { headers: keys.headersFor(request) }),
    onSuccess: () => {
      keys.reset();
      return queryClient.invalidateQueries({ queryKey: salesKeys.customers.lists() });
    },
  });
}

export function useUpdateCustomerMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: CustomerRequest }) => updateCustomer(id, request),
    onSuccess: (customer) =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: salesKeys.customers.lists() }),
        queryClient.invalidateQueries({ queryKey: salesKeys.customers.detail(customer.id) }),
      ]),
    // Someone else saved first: fetch their version, so reopening the form starts from it.
    onError: (error) => (isConcurrencyConflict(error) ? queryClient.invalidateQueries({ queryKey: salesKeys.customers.all() }) : undefined),
  });
}

export function useDeleteCustomerMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => deleteCustomer(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: salesKeys.customers.lists() }),
  });
}
