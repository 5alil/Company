import type { ReactNode } from 'react';
import { cx } from '@shared/lib/cx';
import { Skeleton } from '../Skeleton';
import styles from './DataTable.module.scss';

export interface Column<TRow> {
  key: string;
  header: ReactNode;
  cell: (row: TRow) => ReactNode;
  align?: 'start' | 'end';
  width?: string;
}

export interface DataTableProps<TRow> {
  columns: readonly Column<TRow>[];
  rows: readonly TRow[] | undefined;
  getRowId: (row: TRow) => string;
  isLoading?: boolean;
  /** Shown when not loading and there are no rows. */
  empty?: ReactNode;
  caption?: string;
  skeletonRows?: number;
}

export function DataTable<TRow>({ columns, rows, getRowId, isLoading, empty, caption, skeletonRows = 5 }: DataTableProps<TRow>) {
  const showSkeleton = isLoading && !rows?.length;

  return (
    <div className={styles.wrapper}>
      <table className={styles.table} aria-busy={isLoading || undefined}>
        {caption && <caption className={styles.caption}>{caption}</caption>}
        <thead>
          <tr>
            {columns.map((column) => (
              <th key={column.key} scope="col" className={cx(column.align === 'end' && styles.end)} style={{ inlineSize: column.width }}>
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {showSkeleton &&
            Array.from({ length: skeletonRows }, (_, index) => (
              <tr key={`skeleton-${index}`}>
                {columns.map((column) => (
                  <td key={column.key}>
                    <Skeleton />
                  </td>
                ))}
              </tr>
            ))}
          {!showSkeleton &&
            rows?.map((row) => (
              <tr key={getRowId(row)}>
                {columns.map((column) => (
                  <td key={column.key} className={cx(column.align === 'end' && styles.end)}>
                    {column.cell(row)}
                  </td>
                ))}
              </tr>
            ))}
        </tbody>
      </table>
      {!isLoading && rows?.length === 0 && empty}
    </div>
  );
}
