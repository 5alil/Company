import { useTranslation } from 'react-i18next';
import { DataTable, EmptyState, type Column } from '@shared/ui';
import type { AuditChange } from '../lib/types';
import styles from './ChangesTable.module.scss';

export interface ChangesTableProps {
  changes: readonly AuditChange[];
  /** Accessible name of the table, e.g. "Changes". */
  caption?: string;
}

/**
 * The properties of one data change as Property / Old / New, names as recorded (`Phone`, `ShippingAddress.City`).
 * A created record has no old values and a deleted one no new values; those cells show a dash.
 */
export function ChangesTable({ changes, caption }: ChangesTableProps) {
  const { t } = useTranslation('audit');

  const value = (text: string | null | undefined, kind: 'old' | 'new') =>
    text === null || text === undefined || text === '' ? (
      <span className={styles.none} title={t('changes.noValue')}>
        —
      </span>
    ) : (
      <bdi dir="auto" className={kind === 'old' ? styles.old : styles.new}>
        {text}
      </bdi>
    );

  const columns: Column<AuditChange>[] = [
    {
      key: 'property',
      header: t('changes.property'),
      width: '30%',
      cell: (c) => (
        <bdi dir="ltr" className={styles.property}>
          {c.property}
        </bdi>
      ),
    },
    { key: 'old', header: t('changes.old'), cell: (c) => value(c.oldValue, 'old') },
    { key: 'new', header: t('changes.new'), cell: (c) => value(c.newValue, 'new') },
  ];

  return (
    <DataTable columns={columns} rows={changes} getRowId={(c) => c.property} caption={caption} empty={<EmptyState title={t('changes.none')} />} />
  );
}
