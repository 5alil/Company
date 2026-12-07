import { useTranslation } from 'react-i18next';
import { Navigate } from 'react-router';
import { usePermissions } from '@shared/auth/permissions';
import { appModules } from '../modules';
import { StatusPage } from '../errors/StatusPage';

/** `/`: go to the first sidebar entry the user can open, or show a welcome message. */
export function HomePage() {
  const { t } = useTranslation();
  const { has } = usePermissions();
  const first = appModules.flatMap((module) => module.nav).find((item) => !item.permission || has(item.permission));

  if (first) return <Navigate to={first.path} replace />;
  return (
    <StatusPage title={t('home.title')}>
      <p>{t('home.body')}</p>
    </StatusPage>
  );
}
