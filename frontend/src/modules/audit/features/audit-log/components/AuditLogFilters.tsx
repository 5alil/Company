import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Field, Input, Select, type SelectOption } from '@shared/ui';
import { DateRangeFields } from '../../../shared/components/DateRangeFields';
import styles from './AuditLogFilters.module.scss';

export interface AuditLogFilterValues {
  from: string;
  to: string;
  service: string;
  entityType: string;
  action: string;
  text: string;
}

export interface AuditLogFiltersProps {
  values: AuditLogFilterValues;
  serviceOptions: readonly SelectOption[];
  entityTypeOptions: readonly SelectOption[];
  actionOptions: readonly SelectOption[];
  /** The "who" filter, rendered by the page (it needs its own lookup). */
  userFilter: ReactNode;
  /** Say that the last 7 days are shown (no dates and no request id given). */
  showDefaultRange: boolean;
  canClear: boolean;
  onChange: (patch: Partial<AuditLogFilterValues>) => void;
  onClear: () => void;
}

/** Date range, service, record type, action, user and text. Presentational. */
export function AuditLogFilters({
  values,
  serviceOptions,
  entityTypeOptions,
  actionOptions,
  userFilter,
  showDefaultRange,
  canClear,
  onChange,
  onClear,
}: AuditLogFiltersProps) {
  const { t } = useTranslation('audit');

  return (
    <section className={styles.filters} aria-label={t('filters.label')}>
      <div className={styles.grid}>
        <DateRangeFields from={values.from} to={values.to} onChange={(range) => onChange(range)} />
        <Field label={t('filters.service')}>
          {(field) => (
            <Select
              {...field}
              options={serviceOptions}
              placeholder={t('filters.allServices')}
              value={values.service}
              // Record types belong to a service: changing the service resets the type.
              onChange={(event) => onChange({ service: event.target.value, entityType: '' })}
            />
          )}
        </Field>
        <Field label={t('filters.entityType')}>
          {(field) => (
            <Select
              {...field}
              options={entityTypeOptions}
              placeholder={t('filters.allEntityTypes')}
              value={values.entityType}
              onChange={(event) => onChange({ entityType: event.target.value })}
            />
          )}
        </Field>
        <Field label={t('filters.action')}>
          {(field) => (
            <Select
              {...field}
              options={actionOptions}
              placeholder={t('filters.allActions')}
              value={values.action}
              onChange={(event) => onChange({ action: event.target.value })}
            />
          )}
        </Field>
        {userFilter}
        <Field label={t('filters.text')}>
          {(field) => (
            <Input
              {...field}
              type="search"
              value={values.text}
              placeholder={t('filters.textPlaceholder')}
              onChange={(event) => onChange({ text: event.target.value })}
            />
          )}
        </Field>
      </div>
      <div className={styles.footer}>
        <p className={styles.hint}>{showDefaultRange ? t('filters.defaultRange') : null}</p>
        {canClear && (
          <Button size="sm" variant="ghost" onClick={onClear}>
            {t('filters.clear')}
          </Button>
        )}
      </div>
    </section>
  );
}
