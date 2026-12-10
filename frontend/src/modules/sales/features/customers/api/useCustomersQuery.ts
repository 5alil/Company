import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { listCustomers } from '@shared/api/generated/sales/sales';
import type { ListCustomersParams } from '@shared/api/generated/sales/model';
import { salesKeys } from '../../../shared/api/queryKeys';

/**
 * One page of customers (cursor paging, round-3 item 4). Keeps the previous page on screen while the next one loads.
 * Ask for `includeTotal` only on the first page of a search: counting is the expensive part of a list request.
 */
export function useCustomersQuery(params: ListCustomersParams) {
  return useQuery({
    queryKey: salesKeys.customers.list(params),
    queryFn: ({ signal }) => listCustomers(params, { signal }),
    placeholderData: keepPreviousData,
  });
}
