import type { ReactNode } from 'react';
import { get, useFormContext, type FieldValues, type Path } from 'react-hook-form';
import { Input, Textarea, type InputProps } from '../../primitives/Input';
import { Field } from '../Field';

/** Error messages are i18n keys or plain text; pass `translateError` to resolve keys. */
export interface FormFieldProps<TValues extends FieldValues> extends Omit<InputProps, 'name' | 'id' | 'invalid'> {
  name: Path<TValues>;
  label: ReactNode;
  hint?: ReactNode;
  multiline?: boolean;
  translateError?: (message: string) => string;
}

/** Text/number input bound to the surrounding <FormProvider>. */
export function FormField<TValues extends FieldValues>({
  name,
  label,
  hint,
  multiline,
  required,
  type,
  translateError = (message) => message,
  ...rest
}: FormFieldProps<TValues>) {
  const {
    register,
    formState: { errors },
  } = useFormContext<TValues>();
  const message = (get(errors, name) as { message?: string } | undefined)?.message;
  const registration = register(name, type === 'number' ? { valueAsNumber: true } : undefined);

  return (
    <Field label={label} hint={hint} required={required} error={message ? translateError(message) : undefined}>
      {({ invalid, ...aria }) =>
        multiline ? (
          <Textarea {...aria} invalid={invalid} {...registration} />
        ) : (
          <Input {...aria} type={type} invalid={invalid} {...rest} {...registration} />
        )
      }
    </Field>
  );
}
