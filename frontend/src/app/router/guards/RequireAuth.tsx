import { useEffect, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Outlet, useLocation } from 'react-router';
import { Button, Spinner } from '@shared/ui';
import { useAuth } from '../../auth/useAuth';
import { StatusPage } from '../../errors/StatusPage';

/** Renders its children (or <Outlet/>) only for a signed-in user; otherwise sends them to SSO. */
export function RequireAuth({ children }: { children?: ReactNode }) {
  const { status, login, retry } = useAuth();
  const location = useLocation();
  const { t } = useTranslation();

  useEffect(() => {
    if (status === 'anonymous') login(`${location.pathname}${location.search}`);
  }, [status, login, location.pathname, location.search]);

  if (status === 'authenticated') return children ?? <Outlet />;

  if (status === 'error') {
    return (
      <StatusPage
        title={t('errors.unexpectedTitle')}
        actions={
          <Button variant="primary" onClick={retry}>
            {t('actions.retry')}
          </Button>
        }
      >
        <p>{t('errors.network')}</p>
      </StatusPage>
    );
  }

  const label = status === 'anonymous' ? t('auth.redirecting') : t('table.loading');
  return (
    <StatusPage title={label}>
      <Spinner size="lg" label={label} />
    </StatusPage>
  );
}
