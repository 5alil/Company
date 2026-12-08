import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router';
import { safeRedirectPath } from '@shared/lib/safeRedirect';
import { Button, Spinner } from '@shared/ui';
import { StatusPage } from '../errors/StatusPage';
import { useAuth } from './useAuth';

/** Route /auth/callback: receives Identity's redirect (?code=&state=&iss=) and completes login through Web.Bff. */
export function AuthCallbackPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const { completeLogin, login } = useAuth();
  const code = params.get('code');
  const state = params.get('state');
  const iss = params.get('iss');
  const returnTo = safeRedirectPath(state);
  const [failed, setFailed] = useState(!code);
  const started = useRef(false);

  useEffect(() => {
    // StrictMode runs effects twice in dev; an authorization code can be used only once.
    if (started.current || !code) return;
    started.current = true;

    completeLogin({ code, state, iss })
      .then(() => navigate(returnTo, { replace: true }))
      .catch(() => setFailed(true));
  }, [code, state, iss, completeLogin, navigate, returnTo]);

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
