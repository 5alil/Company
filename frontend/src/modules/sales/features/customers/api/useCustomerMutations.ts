import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createCustomer, deleteCustomer, updateCustomer } from '@shared/api/generated/sales/sales';
import type { CustomerRequest } from '@shared/api/generated/sales/model';
import { salesKeys } from '../../../shared/api/queryKeys';

/** Create, update and delete. Each one refreshes every customers list on success. */

export function useCreateCustomerMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CustomerRequest) => createCustomer(request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: salesKeys.customers.lists() }),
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
  });
}

export function useDeleteCustomerMutation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => deleteCustomer(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: salesKeys.customers.lists() }),
  });
}
