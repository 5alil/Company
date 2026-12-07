import type { InputHTMLAttributes, Ref } from 'react';
import { cx } from '@shared/lib/cx';
import styles from './Input.module.scss';

export interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  invalid?: boolean;
  ref?: Ref<HTMLInputElement>;
}

export function Input({ invalid, className, ...rest }: InputProps) {
  return <input className={cx(styles.input, className)} aria-invalid={invalid || undefined} {...rest} />;
}

export interface TextareaProps extends InputHTMLAttributes<HTMLTextAreaElement> {
  invalid?: boolean;
  rows?: number;
  ref?: Ref<HTMLTextAreaElement>;
}

export function Textarea({ invalid, className, rows = 3, ...rest }: TextareaProps) {
  return <textarea className={cx(styles.input, styles.textarea, className)} rows={rows} aria-invalid={invalid || undefined} {...rest} />;
}
