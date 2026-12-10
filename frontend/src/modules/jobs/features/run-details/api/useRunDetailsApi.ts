import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { cancelJobRun, getJobRun, retryJobRun } from '@shared/api/generated/jobs/jobs';
import { useIdempotencyKeys } from '@shared/api/idempotency';
import { isApiError } from '@shared/api/problemDetails';
import { jobsKeys } from '../../../shared/api/queryKeys';
import { pollInterval } from '../../../shared/lib/polling';
import { isFinalState } from '../../../shared/lib/runState';

/** One run with its events and attempts. Polled every 5 s while the tab is visible and the run is not final. */
export function useRunDetailsQuery(service: string, runId: string) {
  return useQuery({
    queryKey: jobsKeys.run(service, runId),
    queryFn: ({ signal }) => getJobRun(service, runId, { signal }),
    refetchInterval: (query) => pollInterval(query, (run) => isFinalState(run?.state)),
    refetchIntervalInBackground: false,
  });
}

/**
 * Retry (Failed / Cancelled) or cancel (Scheduled / Queued / Running). Every POST carries an `Idempotency-Key` made once
 * per user action: the same key after a lost answer, a new one after a success or a definite refusal (4xx).
 * Refreshes the run, the runs list, the definitions (last run) and the overview counts.
 */
export function useRunActionMutation(service: string, runId: string) {
  const queryClient = useQueryClient();
  const keys = useIdempotencyKeys();
  return useMutation({
    mutationFn: (action: 'retry' | 'cancel') => {
      const options = { headers: keys.headersFor({ runId, action }) };
      return action === 'retry' ? retryJobRun(service, runId, options) : cancelJobRun(service, runId, options);
    },
    onSuccess: () => {
      keys.reset();
      return Promise.all([
        queryClient.invalidateQueries({ queryKey: jobsKeys.runs(service) }),
        queryClient.invalidateQueries({ queryKey: jobsKeys.definitions(service) }),
        queryClient.invalidateQueries({ queryKey: jobsKeys.overview() }),
      ]);
    },
    onError: (error) => {
      if (isApiError(error) && error.status < 500) keys.reset();
      // 409: the run moved on (finished, or someone else acted): show its current state.
      if (isApiError(error) && error.status === 409) return queryClient.invalidateQueries({ queryKey: jobsKeys.run(service, runId) });
    },
  });
}
