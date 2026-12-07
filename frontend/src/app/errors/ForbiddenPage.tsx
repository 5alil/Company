import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { StatusPage } from './StatusPage';

export function ForbiddenPage() {
  const { t } = useTranslation();
  return (
    <StatusPage code="403" title={t('errors.forbiddenTitle')} actions={<Link to="/">{t('errors.goHome')}</Link>}>
      <p>{t('errors.forbiddenBody')}</p>
    </StatusPage>
  );
}
