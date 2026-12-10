import { useMutation, useQueryClient } from '@tanstack/react-query';
import { pauseJobDefinition, resumeJobDefinition, startJobRun } from '@shared/api/generated/jobs/jobs';
import type { StartJobRunRequest } from '@shared/api/generated/jobs/model';
import { useIdempotencyKeys, type IdempotencyKeys } from '@shared/api/idempotency';
import { isApiError } from '@shared/api/problemDetails';
import { jobsKeys } from '../../../shared/api/queryKeys';

/**
 * Every POST of the worker requires `Idempotency-Key` (J5). One key per user action: pressing the button again after a
 * lost answer (network error, 5xx) sends the same key and gets the first answer; a success or a definite refusal (4xx)
 * ends the action, so the next press is a new one.
 */
function endActionOnAnswer(keys: IdempotencyKeys) {
  return {
    onSuccess: () => keys.reset(),
    onError: (error: unknown) => {
      if (isApiError(error) && error.status < 500) keys.reset();
    },
  };
}

/** Run now (`runAtUtc` null) or at a time. Refreshes the runs, the definitions (last run) and the overview counts. */
export function useStartRunMutation(service: string) {
  const queryClient = useQueryClient();
  const keys = useIdempotencyKeys();
  const answer = endActionOnAnswer(keys);
  return useMutation({
    mutationFn: ({ definitionId, request }: { definitionId: string; request: StartJobRunRequest }) =>
      startJobRun(service, definitionId, request, { headers: keys.headersFor({ definitionId, request }) }),
    onSuccess: () => {
      answer.onSuccess();
      return Promise.all([
        queryClient.invalidateQueries({ queryKey: jobsKeys.runs(service) }),
        queryClient.invalidateQueries({ queryKey: jobsKeys.definitions(service) }),
        queryClient.invalidateQueries({ queryKey: jobsKeys.overview() }),
      ]);
    },
    onError: answer.onError,
  });
}

/** Pause or resume a recurring definition's schedule. Refreshes the definitions (paused flag, next run). */
export function usePauseResumeMutation(service: string) {
  const queryClient = useQueryClient();
  const keys = useIdempotencyKeys();
  const answer = endActionOnAnswer(keys);
  return useMutation({
    mutationFn: ({ definitionId, action }: { definitionId: string; action: 'pause' | 'resume' }) => {
      const options = { headers: keys.headersFor({ definitionId, action }) };
      return action === 'pause' ? pauseJobDefinition(service, definitionId, options) : resumeJobDefinition(service, definitionId, options);
    },
    onSuccess: () => {
      answer.onSuccess();
      return queryClient.invalidateQueries({ queryKey: jobsKeys.definitions(service) });
    },
    onError: answer.onError,
  });
}
