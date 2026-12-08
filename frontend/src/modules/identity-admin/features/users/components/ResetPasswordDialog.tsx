import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useId, type ReactNode } from 'react';
import { FormProvider, useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, FormField } from '@shared/ui';
import { resetPasswordSchema, type ResetPasswordFormValues } from '../schema';
import styles from './UserFormDialog.module.scss';

export interface ResetPasswordDialogProps {
  /** The user's display name, or null when closed. */
  userName: string | null;
  isPending: boolean;
  fieldErrors?: Partial<Record<keyof ResetPasswordFormValues, string>>;
  formError?: ReactNode;
  onSubmit: (values: ResetPasswordFormValues) => void;
  onClose: () => void;
}

/** Temporary password set by an administrator. Presentational: props in, events out. */
export function ResetPasswordDialog({ userName, isPending, fieldErrors, formError, onSubmit, onClose }: ResetPasswordDialogProps) {
  const { t } = useTranslation('identity-admin');
  const formId = useId();
  const open = userName !== null;
  const form = useForm<ResetPasswordFormValues>({ resolver: zodResolver(resetPasswordSchema), defaultValues: { newPassword: '' } });
  const { reset, setError } = form;

  useEffect(() => {
    if (open) reset({ newPassword: '' });
  }, [open, reset]);

  useEffect(() => {
    for (const [field, message] of Object.entries(fieldErrors ?? {})) {
      if (message) setError(field as keyof ResetPasswordFormValues, { type: 'server', message });
    }
  }, [fieldErrors, setError]);

  const translateError = (message: string) => (message.startsWith('users.') ? t(message) : message);

  return (
    <Dialog
      open={open}
      onClose={() => !isPending && onClose()}
      title={t('users.resetTitle', { name: userName ?? '' })}
      footer={
        <>
          <Button onClick={onClose} disabled={isPending}>
            {t('common:actions.cancel')}
          </Button>
          <Button type="submit" form={formId} variant="primary" isLoading={isPending}>
            {t('users.resetPassword')}
          </Button>
        </>
      }
    >
      <p>{t('users.resetBody')}</p>
      {formError}
      <FormProvider {...form}>
        <form id={formId} className={styles.form} noValidate onSubmit={form.handleSubmit(onSubmit)}>
          <FormField<ResetPasswordFormValues>
            name="newPassword"
            type="password"
            label={t('users.fields.newPassword')}
            hint={t('users.passwordHint')}
            required
            dir="ltr"
            autoComplete="new-password"
            translateError={translateError}
          />
        </form>
      </FormProvider>
    </Dialog>
  );
}
