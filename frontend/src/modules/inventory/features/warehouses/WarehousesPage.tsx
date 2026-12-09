import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { WarehouseDto } from '@shared/api/generated/inventory/model';
import { isApiError, isConcurrencyConflict } from '@shared/api/problemDetails';
import { Can } from '@shared/auth/permissions';
import { useDebounce } from '@shared/hooks/useDebounce';
import { Button, ConfirmDialog, EmptyState, ErrorAlert, Input, LoadError, Pagination } from '@shared/ui';
import { inventoryPermissions } from '../../permissions';
import { useCreateWarehouseMutation, useDeleteWarehouseMutation, useUpdateWarehouseMutation } from './api/useWarehouseMutations';
import { useWarehousesQuery } from './api/useWarehousesQuery';
import { WarehouseFormDialog } from './components/WarehouseFormDialog';
import { WarehousesTable } from './components/WarehousesTable';
import type { WarehouseFormValues } from './schema';
import styles from './WarehousesPage.module.scss';

const PAGE_SIZE = 10;

type FormState = { mode: 'closed' } | { mode: 'create' } | { mode: 'edit'; warehouse: WarehouseDto };

/**
 * Turns a failed save into per-field messages: 409 → "code taken", 400 → the server's field messages. A stale version
 * (someone else saved first) is no field's fault: none, so the form shows the reload message instead.
 */
function toFieldErrors(error: unknown): Partial<Record<keyof WarehouseFormValues, string>> | undefined {
  if (!isApiError(error) || isConcurrencyConflict(error)) return undefined;
  if (error.status === 409) return { code: 'warehouses.validation.codeTaken' };
  return error.fieldErrors;
}

/** Warehouses CRUD: list + search + paging, create/edit in a dialog, delete with confirmation. */
export function WarehousesPage() {
  const { t } = useTranslation('inventory');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [form, setForm] = useState<FormState>({ mode: 'closed' });
  const [toDelete, setToDelete] = useState<WarehouseDto | null>(null);
  const debouncedSearch = useDebounce(search.trim(), 300);

  const warehousesQuery = useWarehousesQuery({ search: debouncedSearch || undefined, page, pageSize: PAGE_SIZE });
  const createMutation = useCreateWarehouseMutation();
  const updateMutation = useUpdateWarehouseMutation();
  const deleteMutation = useDeleteWarehouseMutation();
  const saveMutation = form.mode === 'edit' ? updateMutation : createMutation;

  const openForm = (next: FormState) => {
    createMutation.reset();
    updateMutation.reset();
    setForm(next);
  };

  const handleSubmit = (values: WarehouseFormValues) => {
    const onSuccess = () => setForm({ mode: 'closed' });
    if (form.mode === 'edit') updateMutation.mutate({ id: form.warehouse.id, request: { ...values, version: form.warehouse.version } }, { onSuccess });
    else createMutation.mutate(values, { onSuccess });
  };

  const handleDelete = () => {
    if (!toDelete) return;
    deleteMutation.mutate(toDelete.id, {
      onSuccess: () => {
        setToDelete(null);
        // Deleting the last row of a page moves back one page.
        if (warehousesQuery.data?.items.length === 1 && page > 1) setPage(page - 1);
      },
    });
  };

  // Stable references: the dialog resets / sets errors when these change, not on every render.
  const editedWarehouse = form.mode === 'edit' ? form.warehouse : undefined;
  const initialValues = useMemo<WarehouseFormValues | undefined>(
    () => (editedWarehouse ? { code: editedWarehouse.code, name: editedWarehouse.name, location: editedWarehouse.location } : undefined),
    [editedWarehouse],
  );
  const fieldErrors = useMemo(() => toFieldErrors(saveMutation.error), [saveMutation.error]);
  const hasFieldErrors = fieldErrors && Object.keys(fieldErrors).length > 0;
  const data = warehousesQuery.data;

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <h1>{t('warehouses.title')}</h1>
          <p className={styles.subtitle}>{t('warehouses.subtitle')}</p>
        </div>
        <Can permission={inventoryPermissions.warehouses.manage}>
          <Button variant="primary" onClick={() => openForm({ mode: 'create' })}>
            {t('warehouses.new')}
          </Button>
        </Can>
      </header>

      <Input
        type="search"
        className={styles.search}
        value={search}
        placeholder={t('warehouses.searchPlaceholder')}
        aria-label={t('warehouses.searchLabel')}
        onChange={(event) => {
          setSearch(event.target.value);
          setPage(1);
        }}
      />

      {warehousesQuery.isError ? (
        <LoadError error={warehousesQuery.error} title={t('warehouses.loadFailed')} onRetry={() => void warehousesQuery.refetch()} />
      ) : (
        <>
          <WarehousesTable
            warehouses={data?.items}
            isLoading={warehousesQuery.isPending}
            onEdit={(warehouse) => openForm({ mode: 'edit', warehouse })}
            onDelete={(warehouse) => {
              deleteMutation.reset();
              setToDelete(warehouse);
            }}
            empty={
              debouncedSearch ? (
                <EmptyState title={t('warehouses.noMatches')} />
              ) : (
                <EmptyState title={t('warehouses.emptyTitle')}>{t('warehouses.emptyBody')}</EmptyState>
              )
            }
          />
          {data && data.totalCount > 0 && (
            <Pagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} onPageChange={setPage} />
          )}
        </>
      )}

      <WarehouseFormDialog
        open={form.mode !== 'closed'}
        title={form.mode === 'edit' ? t('warehouses.editTitle') : t('warehouses.createTitle')}
        initialValues={initialValues}
        isPending={saveMutation.isPending}
        fieldErrors={fieldErrors}
        formError={saveMutation.isError && !hasFieldErrors ? <ErrorAlert error={saveMutation.error} title={t('warehouses.saveFailed')} /> : undefined}
        onSubmit={handleSubmit}
        onClose={() => setForm({ mode: 'closed' })}
      />

      <ConfirmDialog
        open={toDelete !== null}
        title={t('warehouses.deleteTitle')}
        tone="danger"
        confirmLabel={t('warehouses.delete')}
        isPending={deleteMutation.isPending}
        error={deleteMutation.isError ? <ErrorAlert error={deleteMutation.error} title={t('warehouses.deleteFailed')} /> : undefined}
        onConfirm={handleDelete}
        onCancel={() => setToDelete(null)}
      >
        <p>{t('warehouses.deleteBody', { name: toDelete?.name ?? '', code: toDelete?.code ?? '' })}</p>
      </ConfirmDialog>
    </div>
  );
}
