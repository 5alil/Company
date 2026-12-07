import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { Outlet, useLocation } from 'react-router';
import { useDisclosure } from '@shared/hooks/useDisclosure';
import styles from './AppShell.module.scss';
import { Sidebar } from './Sidebar';
import { Topbar } from './Topbar';

/** Page frame: sidebar + topbar + content outlet. On mobile the sidebar is a drawer. */
export function AppShell() {
  const { t } = useTranslation();
  const nav = useDisclosure();
  const location = useLocation();
  const closeNav = nav.close;

  useEffect(closeNav, [location.pathname, closeNav]);

  return (
    <div className={styles.shell} data-nav-open={nav.isOpen || undefined}>
      <a href="#main" className={styles.skipLink}>
        {t('app.skipToContent')}
      </a>
      <Topbar isNavOpen={nav.isOpen} onToggleNav={nav.toggle} />
      <Sidebar id="app-sidebar" />
      {nav.isOpen && <div className={styles.backdrop} onClick={nav.close} aria-hidden />}
      <main id="main" className={styles.main} tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  );
}
