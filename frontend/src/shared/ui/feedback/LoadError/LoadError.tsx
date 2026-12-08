import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError } from '@shared/api/problemDetails';
import { Button } from '../../primitives/Button';
import { Alert } from '../Alert';

export interface LoadErrorProps {
  error: unknown;
  /** Shown for every failure except 403, e.g. "Users could not be loaded." */
  title: ReactNode;
  onRetry?: () => void;
}

/**
 * A failed read. 403 (the user lost the permission, or never had it) says so and offers no retry: trying again
 * fails the same way. Anything else shows `title` and a retry button.
 */
export function LoadError({ error, title, onRetry }: LoadErrorProps) {
  const { t } = useTranslation();

  if (isApiError(error) && error.isForbidden) {
    return <Alert tone="warning" title={t('errors.forbiddenTitle')}>{t('errors.forbiddenActionBody')}</Alert>;
  }
  return <Alert tone="danger" title={title} action={onRetry && <Button onClick={onRetry}>{t('actions.retry')}</Button>} />;
}
