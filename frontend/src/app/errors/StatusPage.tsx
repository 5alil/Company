import type { ReactNode } from 'react';
import styles from './StatusPage.module.scss';

/** Full-area message used by 404 / 403 / error / logged-out / loading screens. */
export function StatusPage({ code, title, children, actions }: { code?: string; title: ReactNode; children?: ReactNode; actions?: ReactNode }) {
  return (
    <section className={styles.page}>
      {code && <p className={styles.code}>{code}</p>}
      <h1 className={styles.title}>{title}</h1>
      {children && <div className={styles.body}>{children}</div>}
      {actions && <div className={styles.actions}>{actions}</div>}
    </section>
  );
}
