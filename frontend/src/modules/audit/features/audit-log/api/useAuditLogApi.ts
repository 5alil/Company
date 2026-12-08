import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { getAuditFacets, listAuditUsers, searchAuditRecords } from '@shared/api/generated/audit/audit';
import type { SearchAuditRecordsParams } from '@shared/api/generated/audit/model';
import { auditKeys } from '../../../shared/api/queryKeys';

export const PAGE_SIZE = 25;

/** Data changes, newest first, one page at a time ("Load more" asks for the next cursor). */
export function useAuditRecordsQuery(params: Omit<SearchAuditRecordsParams, 'cursor' | 'pageSize'>) {
  const filters = { ...params, pageSize: PAGE_SIZE };
  return useInfiniteQuery({
    queryKey: auditKeys.records.list(filters),
    queryFn: ({ pageParam, signal }) => searchAuditRecords({ ...filters, cursor: pageParam }, { signal }),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
    placeholderData: keepPreviousData,
  });
}

/** Services with their entity types, and the actions present: the filter drop-downs. */
export function useAuditFacetsQuery() {
  return useQuery({
    queryKey: auditKeys.facets(),
    queryFn: ({ signal }) => getAuditFacets({ signal }),
    staleTime: 60_000,
  });
}

/** Users matching `search` for the "who" filter; nothing is asked while the search is empty. */
export function useAuditUsersQuery(search: string) {
  return useQuery({
    queryKey: auditKeys.users(search),
    queryFn: ({ signal }) => listAuditUsers({ search, limit: 8 }, { signal }),
    enabled: search.length > 0,
    placeholderData: keepPreviousData,
  });
}
