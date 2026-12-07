import { useTranslation } from 'react-i18next';
import { SUPPORTED_LOCALES } from '@shared/i18n/config';
import { cx } from '@shared/lib/cx';
import { Button, Select } from '@shared/ui';
import { useAuth } from '../auth/useAuth';
import { useTheme } from '../providers/ThemeProvider';
import styles from './UserControls.module.scss';

interface UserControlsProps {
  /**
   * `bar`: a row in the topbar, shown from tablet width up.
   * `drawer`: a stacked block at the bottom of the mobile nav drawer, shown below tablet width.
   * Exactly one is visible at any width; the other is `display: none` (out of the accessibility tree).
   */
  placement: 'bar' | 'drawer';
}

/** Language switch, theme switch, current user and logout. */
export function UserControls({ placement }: UserControlsProps) {
  const { t, i18n } = useTranslation();
  const { user, logout } = useAuth();
  const { theme, toggleTheme } = useTheme();

  return (
    <div className={cx(styles.controls, styles[placement])}>
      {placement === 'drawer' && user && <span className={styles.user}>{user.name}</span>}
      <Select
        aria-label={t('user.language')}
        className={styles.language}
        value={i18n.resolvedLanguage}
        onChange={(event) => void i18n.changeLanguage(event.target.value)}
        options={SUPPORTED_LOCALES.map((lng) => ({ value: lng, label: t(`languages.${lng}`) }))}
      />
      <Button variant="ghost" size="sm" onClick={toggleTheme} aria-label={t('user.theme')}>
        {theme === 'dark' ? t('user.themeLight') : t('user.themeDark')}
      </Button>
      {placement === 'bar' && user && <span className={styles.user}>{user.name}</span>}
      <Button size="sm" onClick={() => void logout()}>
        {t('user.logout')}
      </Button>
    </div>
  );
}
