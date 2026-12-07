import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { StatusPage } from './StatusPage';

export function NotFoundPage() {
  const { t } = useTranslation();
  return (
    <StatusPage code="404" title={t('errors.notFoundTitle')} actions={<Link to="/">{t('errors.goHome')}</Link>}>
      <p>{t('errors.notFoundBody')}</p>
    </StatusPage>
  );
}
