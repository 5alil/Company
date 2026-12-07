import { useTranslation } from 'react-i18next';
import { Button } from '@shared/ui';
import styles from './Topbar.module.scss';
import { UserControls } from './UserControls';

interface TopbarProps {
  isNavOpen: boolean;
  onToggleNav: () => void;
}

/** Menu button (mobile), brand, and the user controls (from tablet up; on mobile they live in the nav drawer). */
export function Topbar({ isNavOpen, onToggleNav }: TopbarProps) {
  const { t } = useTranslation();

  return (
    <header className={styles.topbar}>
      <Button
        variant="ghost"
        className={styles.menuButton}
        aria-controls="app-sidebar"
        aria-expanded={isNavOpen}
        aria-label={isNavOpen ? t('nav.closeMenu') : t('nav.openMenu')}
        onClick={onToggleNav}
      >
        <span aria-hidden>☰</span>
      </Button>
      <span className={styles.brand}>{t('app.name')}</span>
      <UserControls placement="bar" />
    </header>
  );
}
