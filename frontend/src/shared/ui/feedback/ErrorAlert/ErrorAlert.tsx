import type { ReactNode } from 'react';
import { Alert } from '../Alert';
import { ErrorReference, errorReference } from '../ErrorReference';

export interface ErrorAlertProps {
  /** The failure: a 5xx API error adds its reference (with copy) under the title. */
  error: unknown;
  title: ReactNode;
  action?: ReactNode;
}

/** A failed action or save: a danger `Alert`, with the error reference when the server failed (5xx). */
export function ErrorAlert({ error, title, action }: ErrorAlertProps) {
  return (
    <Alert tone="danger" title={title} action={action}>
      {errorReference(error) && <ErrorReference error={error} />}
    </Alert>
  );
}
