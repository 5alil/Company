import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { WarehouseDto } from '@shared/api/generated/inventory/model';
import { Can } from '@shared/auth/permissions';
import { Button, DataTable, type Column } from '@shared/ui';
import { inventoryPermissions } from '../../../permissions';
import styles from './WarehousesTable.module.scss';

export interface WarehousesTableProps {
  warehouses: readonly WarehouseDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  onEdit: (warehouse: WarehouseDto) => void;
  onDelete: (warehouse: WarehouseDto) => void;
}

/** Presentational: props in, events out. No API calls. */
export function WarehousesTable({ warehouses, isLoading, empty, onEdit, onDelete }: WarehousesTableProps) {
  const { t } = useTranslation('inventory');

  const columns: Column<WarehouseDto>[] = [
    { key: 'code', header: t('warehouses.fields.code'), width: '10rem', cell: (w) => <bdi dir="ltr" className={styles.code}>{w.code}</bdi> },
    { key: 'name', header: t('warehouses.fields.name'), cell: (w) => w.name },
    { key: 'location', header: t('warehouses.fields.location'), cell: (w) => w.location },
    {
      key: 'actions',
      header: t('warehouses.actionsColumn'),
      align: 'end',
      width: '11rem',
      cell: (w) => (
        <Can permission={inventoryPermissions.warehouses.manage}>
          <div className={styles.actions}>
            <Button size="sm" variant="ghost" onClick={() => onEdit(w)} aria-label={`${t('warehouses.edit')} ${w.code}`}>
              {t('warehouses.edit')}
            </Button>
            <Button size="sm" variant="ghost" onClick={() => onDelete(w)} aria-label={`${t('warehouses.delete')} ${w.code}`}>
              {t('warehouses.delete')}
            </Button>
          </div>
        </Can>
      ),
    },
  ];

  return <DataTable columns={columns} rows={warehouses} getRowId={(w) => w.id} isLoading={isLoading} empty={empty} caption={t('warehouses.title')} />;
}
