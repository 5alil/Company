import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router';
import { safeRedirectPath } from '@shared/lib/safeRedirect';
import { Button, Spinner } from '@shared/ui';
import { StatusPage } from '../errors/StatusPage';
import { useAuth } from './useAuth';

/** Route /auth/callback: receives the SSO redirect (?code=&state=) and completes login. */
export function AuthCallbackPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const { completeLogin, login } = useAuth();
  const code = params.get('code');
  const returnTo = safeRedirectPath(params.get('state'));
  const [failed, setFailed] = useState(!code);
  const started = useRef(false);

  useEffect(() => {
    // StrictMode runs effects twice in dev; an SSO code can be used only once.
    if (started.current || !code) return;
    started.current = true;

    completeLogin(code)
      .then(() => navigate(returnTo, { replace: true }))
      .catch(() => setFailed(true));
  }, [code, completeLogin, navigate, returnTo]);

  if (failed) {
    return (
      <StatusPage
        title={t('auth.callbackFailed')}
        actions={
          <Button variant="primary" onClick={() => login(returnTo)}>
            {t('auth.signInAgain')}
          </Button>
        }
      />
    );
  }

  return (
    <StatusPage title={t('auth.signingIn')}>
      <Spinner size="lg" label={t('auth.signingIn')} />
    </StatusPage>
  );
}
