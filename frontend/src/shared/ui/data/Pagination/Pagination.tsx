import { useTranslation } from 'react-i18next';
import { Button } from '../../primitives/Button';
import styles from './Pagination.module.scss';

export interface PaginationProps {
  page: number;
  pageSize: number;
  totalCount: number;
  /**
   * Cursor-paged lists: whether the server returned a next cursor. When set, it decides "Next" instead of the count
   * (the total may be from an earlier request while rows were added or removed).
   */
  hasNext?: boolean;
  onPageChange: (page: number) => void;
}

export function Pagination({ page, pageSize, totalCount, hasNext, onPageChange }: PaginationProps) {
  const { t } = useTranslation();
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize));
  const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, totalCount);

  return (
    <nav className={styles.pagination} aria-label={t('pagination.label')}>
      <span className={styles.summary}>{t('pagination.summary', { from, to, total: totalCount })}</span>
      <div className={styles.buttons}>
        <Button size="sm" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
          {t('pagination.previous')}
        </Button>
        <Button size="sm" disabled={hasNext === undefined ? page >= pageCount : !hasNext} onClick={() => onPageChange(page + 1)}>
          {t('pagination.next')}
        </Button>
      </div>
    </nav>
  );
}
