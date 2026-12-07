import type { ReactNode } from 'react';
import { get, useFormContext, type FieldValues, type Path } from 'react-hook-form';
import { Select, type SelectOption } from '../../primitives/Select';
import { Field } from '../Field';

export interface FormSelectProps<TValues extends FieldValues> {
  name: Path<TValues>;
  label: ReactNode;
  options: readonly SelectOption[];
  placeholder?: string;
  hint?: ReactNode;
  required?: boolean;
  translateError?: (message: string) => string;
}

/** <select> bound to the surrounding <FormProvider>. */
export function FormSelect<TValues extends FieldValues>({
  name,
  label,
  options,
  placeholder,
  hint,
  required,
  translateError = (message) => message,
}: FormSelectProps<TValues>) {
  const {
    register,
    formState: { errors },
  } = useFormContext<TValues>();
  const message = (get(errors, name) as { message?: string } | undefined)?.message;

  return (
    <Field label={label} hint={hint} required={required} error={message ? translateError(message) : undefined}>
      {({ invalid, ...aria }) => <Select {...aria} invalid={invalid} options={options} placeholder={placeholder} {...register(name)} />}
    </Field>
  );
}
