import { useTranslation } from 'react-i18next';
import { Button } from '@shared/ui';
import { StatusPage } from '../errors/StatusPage';
import { useAuth } from './useAuth';

export function LoggedOutPage() {
  const { t } = useTranslation();
  const { login } = useAuth();

  return (
    <StatusPage
      title={t('auth.loggedOutTitle')}
      actions={
        <Button variant="primary" onClick={() => login('/')}>
          {t('auth.signInAgain')}
        </Button>
      }
    >
      <p>{t('auth.loggedOutBody')}</p>
    </StatusPage>
  );
}
