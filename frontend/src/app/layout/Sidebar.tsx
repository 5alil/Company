import { useTranslation } from 'react-i18next';
import { NavLink } from 'react-router';
import { usePermissions } from '@shared/auth/permissions';
import { cx } from '@shared/lib/cx';
import type { NavItem } from '@shared/types/module';
import { appModules } from '../modules';
import styles from './Sidebar.module.scss';
import { UserControls } from './UserControls';

/** Built from every module's nav.ts, filtered by the user's permissions. On mobile it also holds the user controls. */
export function Sidebar({ id }: { id: string }) {
  const { t } = useTranslation();
  const { allows } = usePermissions();

  // One section per heading: modules that declare the same navSection are merged, in module order.
  const sections: { heading: string; items: NavItem[] }[] = [];
  for (const module of appModules) {
    const heading = module.navSection ?? `${module.name}:nav.section`;
    const items = module.nav.filter((item) => !item.permission || allows(item.permission));
    if (items.length === 0) continue;
    const section = sections.find((s) => s.heading === heading);
    if (section) section.items.push(...items);
    else sections.push({ heading, items });
  }

  return (
    <nav id={id} className={styles.sidebar} aria-label={t('nav.label')}>
      {sections.map((section) => (
        <section key={section.heading} className={styles.section}>
          <h2 className={styles.heading}>{t(section.heading)}</h2>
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
