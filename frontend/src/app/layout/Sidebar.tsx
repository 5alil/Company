import { useTranslation } from 'react-i18next';
import { NavLink } from 'react-router';
import { usePermissions } from '@shared/auth/permissions';
import { cx } from '@shared/lib/cx';
import { appModules } from '../modules';
import styles from './Sidebar.module.scss';
import { UserControls } from './UserControls';

/** Built from every module's nav.ts, filtered by the user's permissions. On mobile it also holds the user controls. */
export function Sidebar({ id }: { id: string }) {
  const { t } = useTranslation();
  const { allows } = usePermissions();

  const sections = appModules
    .map((module) => ({ name: module.name, items: module.nav.filter((item) => !item.permission || allows(item.permission)) }))
    .filter((section) => section.items.length > 0);

  return (
    <nav id={id} className={styles.sidebar} aria-label={t('nav.label')}>
      {sections.map((section) => (
        <section key={section.name} className={styles.section}>
          <h2 className={styles.heading}>{t(`${section.name}:nav.section`)}</h2>
          <ul role="list" className={styles.list}>
            {section.items.map((item) => (
              <li key={item.path}>
                <NavLink to={item.path} end className={({ isActive }) => cx(styles.link, isActive && styles.active)}>
                  {t(item.labelKey)}
                </NavLink>
              </li>
            ))}
          </ul>
        </section>
      ))}
      <UserControls placement="drawer" />
    </nav>
  );
}
