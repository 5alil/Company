import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useId, type ReactNode } from 'react';
import { Controller, FormProvider, useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import type { CatalogServiceDto } from '@shared/api/generated/authz/model';
import { Alert, Button, Dialog, FormField } from '@shared/ui';
import { emptyRoleForm, roleFormSchema, type RoleFormValues } from '../schema';
import { PermissionPicker } from './PermissionPicker';
import styles from './RoleFormDialog.module.scss';

export interface RoleFormDialogProps {
  open: boolean;
  title: ReactNode;
  /** System roles (and users without Roles.Manage) see the role without changing it. */
  readOnly?: boolean;
  initialValues?: RoleFormValues;
  catalog: readonly CatalogServiceDto[] | undefined;
  catalogFailed?: boolean;
  isPending: boolean;
  fieldErrors?: Partial<Record<keyof RoleFormValues, string>>;
  formError?: ReactNode;
  onSubmit: (values: RoleFormValues) => void;
  onClose: () => void;
}

/** Create/edit/view a role: name, description, and its permissions picked per service. Presentational. */
export function RoleFormDialog({
  open,
  title,
  readOnly,
  initialValues,
  catalog,
  catalogFailed,
  isPending,
  fieldErrors,
  formError,
  onSubmit,
  onClose,
}: RoleFormDialogProps) {
  const { t } = useTranslation('authz-admin');
  const formId = useId();
  const form = useForm<RoleFormValues>({ resolver: zodResolver(roleFormSchema), defaultValues: initialValues ?? emptyRoleForm });
  const { reset, setError } = form;

  useEffect(() => {
    if (open) reset(initialValues ?? emptyRoleForm);
  }, [open, initialValues, reset]);

  useEffect(() => {
    for (const [field, message] of Object.entries(fieldErrors ?? {})) {
      if (message && field) setError(field as keyof RoleFormValues, { type: 'server', message });
    }
  }, [fieldErrors, setError]);

  const translateError = (message: string) => (message.startsWith('roles.') ? t(message) : message);

  return (
    <Dialog
      open={open}
      onClose={() => !isPending && onClose()}
      size="wide"
      title={title}
      footer={
        readOnly ? (
          <Button onClick={onClose}>{t('common:actions.close')}</Button>
        ) : (
          <>
            <Button onClick={onClose} disabled={isPending}>
              {t('common:actions.cancel')}
            </Button>
            <Button type="submit" form={formId} variant="primary" isLoading={isPending} disabled={!catalog}>
              {t('common:actions.save')}
            </Button>
          </>
        )
      }
    >
      {formError}
      <FormProvider {...form}>
        <form id={formId} className={styles.form} noValidate onSubmit={form.handleSubmit(onSubmit)}>
          <fieldset className={styles.fields} disabled={readOnly}>
            <FormField<RoleFormValues> name="name" label={t('roles.fields.name')} required autoComplete="off" translateError={translateError} />
            <FormField<RoleFormValues> name="description" label={t('roles.fields.description')} multiline translateError={translateError} />
          </fieldset>
          {catalog ? (
            <Controller
              control={form.control}
              name="permissions"
              render={({ field, fieldState }) => (
                <PermissionPicker
                  catalog={catalog}
                  value={field.value}
                  held={initialValues?.permissions ?? []}
                  readOnly={readOnly}
                  error={fieldState.error?.message ? translateError(fieldState.error.message) : undefined}
                  onChange={field.onChange}
                />
              )}
            />
          ) : (
            catalogFailed && <Alert tone="warning" title={t('roles.catalogUnavailable')} />
          )}
        </form>
      </FormProvider>
    </Dialog>
  );
}
