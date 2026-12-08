import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Field, Select, type SelectOption } from '@shared/ui';
import { DateRangeFields } from '../../../shared/components/DateRangeFields';
import styles from './SecurityEventsFilters.module.scss';

export interface SecurityEventsFilterValues {
  from: string;
  to: string;
  action: string;
}

export interface SecurityEventsFiltersProps {
  values: SecurityEventsFilterValues;
  eventOptions: readonly SelectOption[];
  /** The user filter, rendered by the page (it needs its own lookup). */
  userFilter: ReactNode;
  canClear: boolean;
  onChange: (patch: Partial<SecurityEventsFilterValues>) => void;
  onClear: () => void;
}

/** Date range, event and user. Presentational. */
export function SecurityEventsFilters({ values, eventOptions, userFilter, canClear, onChange, onClear }: SecurityEventsFiltersProps) {
  const { t } = useTranslation('audit');

  return (
    <section className={styles.filters} aria-label={t('filters.label')}>
      <div className={styles.grid}>
        <DateRangeFields from={values.from} to={values.to} onChange={(range) => onChange(range)} />
        <Field label={t('filters.event')}>
          {(field) => (
            <Select
              {...field}
              options={eventOptions}
              placeholder={t('filters.allEvents')}
              value={values.action}
              onChange={(event) => onChange({ action: event.target.value })}
            />
          )}
        </Field>
        {userFilter}
      </div>
      <div className={styles.footer}>
        <p className={styles.hint}>{!values.from && !values.to ? t('filters.defaultRange') : null}</p>
        {canClear && (
          <Button size="sm" variant="ghost" onClick={onClear}>
            {t('filters.clear')}
          </Button>
        )}
      </div>
    </section>
  );
}
