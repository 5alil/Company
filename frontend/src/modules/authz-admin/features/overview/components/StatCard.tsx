import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { formatNumber } from '@shared/lib/format';
import { cx } from '@shared/lib/cx';
import styles from './StatCard.module.scss';

export interface StatCardProps {
  label: ReactNode;
  value: number;
  /** Where the number leads, when the user may open it. */
  to?: string;
  tone?: 'neutral' | 'warning';
}

/** One number of the overview. Presentational. */
export function StatCard({ label, value, to, tone = 'neutral' }: StatCardProps) {
  const { i18n } = useTranslation();
  const content = (
    <>
      <span className={styles.value}>{formatNumber(value, i18n.language)}</span>
      <span className={styles.label}>{label}</span>
    </>
  );
  return to ? (
    <Link to={to} className={cx(styles.card, styles.link, styles[tone])}>
      {content}
    </Link>
  ) : (
    <div className={cx(styles.card, styles[tone])}>{content}</div>
  );
}
