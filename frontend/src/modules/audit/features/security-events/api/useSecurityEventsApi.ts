import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { getAuditFacets, listAuditUsers, searchAuditRecords } from '@shared/api/generated/audit/audit';
import type { SearchAuditRecordsParams } from '@shared/api/generated/audit/model';
import { auditKeys } from '../../../shared/api/queryKeys';

const PAGE_SIZE = 25;

/** Security events (category `Security`), newest first, one page at a time. */
export function useSecurityEventsQuery(params: Pick<SearchAuditRecordsParams, 'action' | 'entityId' | 'from' | 'to'>) {
  const filters = { ...params, category: 'Security', service: 'Identity', pageSize: PAGE_SIZE };
  return useInfiniteQuery({
    queryKey: auditKeys.records.list(filters),
    queryFn: ({ pageParam, signal }) => searchAuditRecords({ ...filters, cursor: pageParam }, { signal }),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
    placeholderData: keepPreviousData,
  });
}

/** The security events present, for the "event" drop-down. */
export function useSecurityFacetsQuery() {
  return useQuery({
    queryKey: auditKeys.facets(),
    queryFn: ({ signal }) => getAuditFacets({ signal }),
    staleTime: 60_000,
  });
}

/** Users matching `search` for the user filter; nothing is asked while the search is empty. */
export function useSecurityUsersQuery(search: string) {
  return useQuery({
    queryKey: auditKeys.users(search),
    queryFn: ({ signal }) => listAuditUsers({ search, limit: 8 }, { signal }),
    enabled: search.length > 0,
    placeholderData: keepPreviousData,
  });
}
