import { useTranslation } from 'react-i18next';
import { isRouteErrorResponse, useRouteError } from 'react-router';
import { isApiError, NetworkError } from '@shared/api/problemDetails';
import { Button } from '@shared/ui';
import { ForbiddenPage } from './ForbiddenPage';
import { NotFoundPage } from './NotFoundPage';
import { StatusPage } from './StatusPage';

/** Route `errorElement`: catches render, loader and lazy-import errors below it. */
export function AppErrorBoundary() {
  const error = useRouteError();
  const { t } = useTranslation();

  if ((isRouteErrorResponse(error) && error.status === 404) || (isApiError(error) && error.isNotFound)) return <NotFoundPage />;
  if (isApiError(error) && error.isForbidden) return <ForbiddenPage />;

  if (import.meta.env.DEV) console.error(error);

  const reference = isApiError(error) ? (error.problem.traceId ?? error.correlationId) : null;

  return (
    <StatusPage
      title={t('errors.unexpectedTitle')}
      actions={
        <Button variant="primary" onClick={() => window.location.reload()}>
          {t('actions.retry')}
        </Button>
      }
    >
      <p>{error instanceof NetworkError ? t('errors.network') : t('errors.unexpectedBody')}</p>
      {reference && <p>{t('errors.reference', { id: reference })}</p>}
    </StatusPage>
  );
}
