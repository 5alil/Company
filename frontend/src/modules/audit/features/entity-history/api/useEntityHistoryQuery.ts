import { useQuery } from '@tanstack/react-query';
import { getEntityHistory } from '@shared/api/generated/audit/audit';
import { auditKeys } from '../../../shared/api/queryKeys';

/** The API returns at most this many records of one entity. */
export const HISTORY_LIMIT = 500;

/** Every audit record of one entity, oldest first. */
export function useEntityHistoryQuery(service: string, entityType: string, entityId: string) {
  return useQuery({
    queryKey: auditKeys.history(service, entityType, entityId),
    queryFn: ({ signal }) => getEntityHistory(service, entityType, entityId, { signal }),
  });
}
