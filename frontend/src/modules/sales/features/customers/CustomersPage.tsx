import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { CustomerDto, CustomerRequest } from '@shared/api/generated/sales/model';
import { isApiError, isConcurrencyConflict } from '@shared/api/problemDetails';
import { Can } from '@shared/auth/permissions';
import { useDebounce } from '@shared/hooks/useDebounce';
import { Button, ConfirmDialog, EmptyState, ErrorAlert, Input, LoadError, Pagination, type SelectOption } from '@shared/ui';
import { salesPermissions } from '../../permissions';
import { useCreateCustomerMutation, useDeleteCustomerMutation, useUpdateCustomerMutation } from './api/useCustomerMutations';
import { useCustomersQuery } from './api/useCustomersQuery';
import { useSalesWarehousesQuery } from './api/useSalesWarehousesQuery';
import { CustomerFormDialog } from './components/CustomerFormDialog';
import { CustomersTable } from './components/CustomersTable';
import type { CustomerFormValues } from './schema';
import styles from './CustomersPage.module.scss';

const PAGE_SIZE = 10;

type FormState = { mode: 'closed' } | { mode: 'create' } | { mode: 'edit'; customer: CustomerDto };

/**
 * Turns a failed save into per-field messages: 409 → "email taken", 400 → the server's field messages. A stale version
 * (someone else saved first) is no field's fault: none, so the form shows the reload message instead.
 */
function toFieldErrors(error: unknown): Partial<Record<keyof CustomerFormValues, string>> | undefined {
  if (!isApiError(error) || isConcurrencyConflict(error)) return undefined;
  if (error.status === 409) return { email: 'customers.validation.emailTaken' };
  const fieldErrors: Partial<Record<keyof CustomerFormValues, string>> = error.fieldErrors;
  // The warehouse was deleted in Inventory between loading the list and saving.
  if (fieldErrors.defaultWarehouseId) fieldErrors.defaultWarehouseId = 'customers.validation.warehouseUnknown';
  return fieldErrors;
}

/** Form values → API body: '' in the drop-down means "no default warehouse". */
function toRequest(values: CustomerFormValues): CustomerRequest {
  return { ...values, defaultWarehouseId: values.defaultWarehouseId || null };
}

/** Customers CRUD: list + search + paging, create/edit in a dialog, delete with confirmation. */
export function CustomersPage() {
  const { t } = useTranslation('sales');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [form, setForm] = useState<FormState>({ mode: 'closed' });
  const [toDelete, setToDelete] = useState<CustomerDto | null>(null);
  const debouncedSearch = useDebounce(search.trim(), 300);

  const customersQuery = useCustomersQuery({ search: debouncedSearch || undefined, page, pageSize: PAGE_SIZE });
  const createMutation = useCreateCustomerMutation();
  const updateMutation = useUpdateCustomerMutation();
  const deleteMutation = useDeleteCustomerMutation();
  // Loaded when the form opens and refetched live (realtime `sales.warehouses`): a warehouse added in Inventory shows up.
  const warehousesQuery = useSalesWarehousesQuery(form.mode !== 'closed');
  const saveMutation = form.mode === 'edit' ? updateMutation : createMutation;

  const openForm = (next: FormState) => {
    createMutation.reset();
    updateMutation.reset();
    setForm(next);
  };

  const handleSubmit = (values: CustomerFormValues) => {
    const onSuccess = () => setForm({ mode: 'closed' });
    if (form.mode === 'edit') updateMutation.mutate({ id: form.customer.id, request: { ...toRequest(values), version: form.customer.version } }, { onSuccess });
    else createMutation.mutate(toRequest(values), { onSuccess });
  };

  const handleDelete = () => {
    if (!toDelete) return;
    deleteMutation.mutate(toDelete.id, {
      onSuccess: () => {
        setToDelete(null);
        // Deleting the last row of a page moves back one page.
        if (customersQuery.data?.items.length === 1 && page > 1) setPage(page - 1);
      },
    });
  };

  // Stable references: the dialog resets / sets errors when these change, not on every render.
  const editedCustomer = form.mode === 'edit' ? form.customer : undefined;
  const initialValues = useMemo<CustomerFormValues | undefined>(
    () =>
      editedCustomer
        ? {
            name: editedCustomer.name,
            email: editedCustomer.email,
            phone: editedCustomer.phone,
            defaultWarehouseId: editedCustomer.defaultWarehouseId ?? '',
          }
        : undefined,
    [editedCustomer],
  );
  const warehouses = warehousesQuery.data;
  const warehousesFailed = warehousesQuery.isError;
  const warehouseOptions = useMemo<SelectOption[] | undefined>(() => {
    if (!warehouses && !warehousesFailed) return undefined;
    const options = (warehouses ?? []).map((w) => ({ value: w.id, label: `${w.code} - ${w.name} (${w.location})` }));
    // Keep the customer's current warehouse selectable even if Inventory deleted it since.
    const current = editedCustomer?.defaultWarehouseId;
    if (current && !options.some((o) => o.value === current)) {
      options.unshift({ value: current, label: `${editedCustomer.defaultWarehouseName ?? current} (${t('customers.warehouseRemoved')})` });
    }
    return options;
  }, [warehouses, warehousesFailed, editedCustomer, t]);
  const fieldErrors = useMemo(() => toFieldErrors(saveMutation.error), [saveMutation.error]);
  const hasFieldErrors = fieldErrors && Object.keys(fieldErrors).length > 0;
  const data = customersQuery.data;

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <h1>{t('customers.title')}</h1>
          <p className={styles.subtitle}>{t('customers.subtitle')}</p>
        </div>
        <Can permission={salesPermissions.customers.manage}>
          <Button variant="primary" onClick={() => openForm({ mode: 'create' })}>
            {t('customers.new')}
          </Button>
        </Can>
      </header>

      <Input
        type="search"
        className={styles.search}
        value={search}
        placeholder={t('customers.searchPlaceholder')}
        aria-label={t('customers.searchLabel')}
        onChange={(event) => {
          setSearch(event.target.value);
          setPage(1);
        }}
      />

      {customersQuery.isError ? (
        <LoadError error={customersQuery.error} title={t('customers.loadFailed')} onRetry={() => void customersQuery.refetch()} />
      ) : (
        <>
          <CustomersTable
            customers={data?.items}
            isLoading={customersQuery.isPending}
            onEdit={(customer) => openForm({ mode: 'edit', customer })}
            onDelete={(customer) => {
              deleteMutation.reset();
              setToDelete(customer);
            }}
            empty={
              debouncedSearch ? (
                <EmptyState title={t('customers.noMatches')} />
              ) : (
                <EmptyState title={t('customers.emptyTitle')}>{t('customers.emptyBody')}</EmptyState>
              )
            }
          />
          {data && data.totalCount > 0 && (
            <Pagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} onPageChange={setPage} />
          )}
        </>
      )}

      <CustomerFormDialog
        open={form.mode !== 'closed'}
        title={form.mode === 'edit' ? t('customers.editTitle') : t('customers.createTitle')}
        initialValues={initialValues}
        warehouseOptions={warehouseOptions}
        warehouseHint={warehousesFailed ? t('customers.warehousesLoadFailed') : t('customers.warehouseHint')}
        isPending={saveMutation.isPending}
        fieldErrors={fieldErrors}
        formError={saveMutation.isError && !hasFieldErrors ? <ErrorAlert error={saveMutation.error} title={t('customers.saveFailed')} /> : undefined}
        onSubmit={handleSubmit}
        onClose={() => setForm({ mode: 'closed' })}
      />

      <ConfirmDialog
        open={toDelete !== null}
        title={t('customers.deleteTitle')}
        tone="danger"
        confirmLabel={t('customers.delete')}
        isPending={deleteMutation.isPending}
        error={deleteMutation.isError ? <ErrorAlert error={deleteMutation.error} title={t('customers.deleteFailed')} /> : undefined}
        onConfirm={handleDelete}
        onCancel={() => setToDelete(null)}
      >
        <p>{t('customers.deleteBody', { name: toDelete?.name ?? '' })}</p>
      </ConfirmDialog>
    </div>
  );
}
