import { useTranslation } from 'react-i18next';
import { Field, Input } from '@shared/ui';

export interface DateRangeFieldsProps {
  from: string;
  to: string;
  onChange: (range: { from: string; to: string }) => void;
}

/** Two day pickers (`yyyy-mm-dd`, in the user's time zone). Either may stay empty. */
export function DateRangeFields({ from, to, onChange }: DateRangeFieldsProps) {
  const { t } = useTranslation('audit');
  return (
    <>
      <Field label={t('filters.from')}>
        {(field) => (
          <Input {...field} type="date" value={from} max={to || undefined} onChange={(event) => onChange({ from: event.target.value, to })} />
        )}
      </Field>
      <Field label={t('filters.to')}>
        {(field) => (
          <Input {...field} type="date" value={to} min={from || undefined} onChange={(event) => onChange({ from, to: event.target.value })} />
        )}
      </Field>
    </>
  );
}
