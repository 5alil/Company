import { useTranslation } from 'react-i18next';
import { Button } from '@shared/ui';
import { StatusPage } from '../errors/StatusPage';
import { useAuth } from './useAuth';

/**
 * A signed-in user without any permission (for example a new SSO user, decision D4) sees this instead of the app,
 * until an administrator gives them a role.
 */
export function NoAccessPage() {
  const { t } = useTranslation();
  const { user, logout } = useAuth();

  return (
    <StatusPage
      title={t('auth.noAccessTitle')}
      actions={
        <Button variant="primary" onClick={() => void logout()}>
          {t('auth.signOut')}
        </Button>
      }
    >
      {user && <p>{user.name}</p>}
      <p>{t('auth.noAccessBody')}</p>
    </StatusPage>
  );
}
