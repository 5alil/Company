import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useId, type ReactNode } from 'react';
import { FormProvider, useForm, type Resolver } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, FormField } from '@shared/ui';
import { createUserSchema, editUserSchema, emptyCreateUserForm, type CreateUserFormValues } from '../schema';
import styles from './UserFormDialog.module.scss';

export interface UserFormDialogProps {
  open: boolean;
  /** create: user name, profile and a temporary password. edit: profile only (the user name never changes). */
  mode: 'create' | 'edit';
  /** Values to start from (edit). */
  initialValues?: Pick<CreateUserFormValues, 'displayName' | 'email'>;
  isPending: boolean;
  /** Server-side field errors (i18n keys or plain text), applied to the matching inputs. */
  fieldErrors?: Partial<Record<keyof CreateUserFormValues, string>>;
  /** Server error that belongs to no field, rendered above the form. */
  formError?: ReactNode;
  onSubmit: (values: CreateUserFormValues) => void;
  onClose: () => void;
}

/** Create/edit a local user in a modal. Presentational: props in, events out. No API calls. */
export function UserFormDialog({ open, mode, initialValues, isPending, fieldErrors, formError, onSubmit, onClose }: UserFormDialogProps) {
  const { t } = useTranslation('identity-admin');
  const formId = useId();
  // Edit validates the profile fields only; the hidden ones keep their empty defaults.
  const resolver = (mode === 'create' ? zodResolver(createUserSchema) : zodResolver(editUserSchema)) as unknown as Resolver<CreateUserFormValues>;
  const form = useForm<CreateUserFormValues>({ resolver, defaultValues: emptyCreateUserForm });
  const { reset, setError } = form;

  useEffect(() => {
    if (open) reset({ ...emptyCreateUserForm, ...initialValues });
  }, [open, initialValues, reset]);

  useEffect(() => {
    for (const [field, message] of Object.entries(fieldErrors ?? {})) {
      if (message) setError(field as keyof CreateUserFormValues, { type: 'server', message });
    }
  }, [fieldErrors, setError]);

  const translateError = (message: string) => (message.startsWith('users.') ? t(message) : message);

  return (
    <Dialog
      open={open}
      onClose={() => !isPending && onClose()}
      title={mode === 'create' ? t('users.createTitle') : t('users.editTitle')}
      footer={
        <>
          <Button onClick={onClose} disabled={isPending}>
            {t('common:actions.cancel')}
          </Button>
          <Button type="submit" form={formId} variant="primary" isLoading={isPending}>
            {t('common:actions.save')}
          </Button>
        </>
      }
    >
      {formError}
      <FormProvider {...form}>
        <form id={formId} className={styles.form} noValidate onSubmit={form.handleSubmit(onSubmit)}>
          {mode === 'create' && (
            <FormField<CreateUserFormValues>
              name="userName"
              label={t('users.fields.userName')}
              hint={t('users.userNameHint')}
              required
              dir="ltr"
              autoComplete="off"
              translateError={translateError}
            />
          )}
          <FormField<CreateUserFormValues> name="displayName" label={t('users.fields.displayName')} required translateError={translateError} />
          <FormField<CreateUserFormValues>
            name="email"
            type="email"
            label={t('users.fields.email')}
            required
            dir="ltr"
            autoComplete="off"
            translateError={translateError}
          />
          {mode === 'create' && (
            <FormField<CreateUserFormValues>
              name="initialPassword"
              type="password"
              label={t('users.fields.initialPassword')}
              hint={t('users.passwordHint')}
              required
              dir="ltr"
              autoComplete="new-password"
              translateError={translateError}
            />
          )}
        </form>
      </FormProvider>
    </Dialog>
  );
}
